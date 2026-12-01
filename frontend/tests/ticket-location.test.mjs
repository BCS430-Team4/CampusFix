import assert from 'node:assert/strict';
import { afterEach, beforeEach, test } from 'node:test';
import { CampusFixAPI as api, TicketCreatedError, isOpenUnassigned } from '../src/lib/api.ts';
import { CampusFixAPI as legacyApi, getIssue } from '../src/lib/api.js';
import { getIssue as generatedGetIssue } from '../src/lib/api/generated.ts';

const coords = { latitude: 40.750924, longitude: -73.431257, isApproximate: true };
const savedAt = '2026-11-30T12:00:00Z';
const issue = {
	id: 977,
	title: 'Broken walkway light',
	description: 'Lamp flickers',
	photoUrl: null,
	status: 'Open',
	priority: null,
	reporterId: 'reporter-1',
	reporterName: 'Pat',
	categoryId: 3,
	categoryName: 'Electrical',
	locationId: null,
	locationName: null,
	specificLocationDetails: null,
	asset: null,
	latitude: null,
	longitude: null,
	technicianId: null,
	technicianName: null,
	upvoteCount: 0,
	hasUpvoted: false,
	createdAt: savedAt,
	updatedAt: savedAt,
	completedAt: null,
	completionNotes: null
};
const detail = (fields = {}) => ({
	...issue,
	photos: [],
	assignments: [],
	statusLogs: [],
	comments: [],
	...fields
});
const summary = (fields = {}) => ({ ...issue, photoCount: 0, commentCount: 0, ...fields });
const photo = {
	id: 9,
	url: '/api/issues/977/photos/9',
	fileName: 'walkway.png',
	contentType: 'image/png',
	objectKey: 'server-generated-key.png',
	createdAt: savedAt
};
const photoFile = new File(['photo'], 'walkway.png', { type: 'image/png' });
const input = { title: issue.title, category: 'Electrical', room: '', building: '' };
const profile = { id: 'tech-1', displayName: 'Sam', roles: ['Technician'] };
const originalFetch = globalThis.fetch;
let exchanges;

// Each expected exchange is consumed exactly once, including its credential mode and body.
function expectRequest(method, path, response, status = 200, verifyBody) {
	exchanges.push({ method, path, response, status, verifyBody });
}
beforeEach(() => {
	exchanges = [];
	globalThis.fetch = async (url, options) => {
		const expected = exchanges.shift();
		assert.ok(expected, `Unexpected request: ${options.method} ${url}`);
		assert.equal(url, expected.path);
		assert.equal(options.method ?? 'GET', expected.method);
		assert.equal(options.credentials, 'include');
		if (expected.verifyBody) expected.verifyBody(options.body, new Headers(options.headers));
		else assert.equal(options.body, undefined);
		return new Response(
			expected.response === undefined ? null : JSON.stringify(expected.response),
			{
				status: expected.status,
				headers: { 'Content-Type': 'application/json' }
			}
		);
	};
});
afterEach(() => {
	globalThis.fetch = originalFetch;
	assert.deepEqual(exchanges, [], 'Every expected request must have run');
});
function jsonEquals(expected) {
	return (body, headers) => {
		assert.match(headers.get('content-type'), /application\/json/i);
		assert.deepEqual(JSON.parse(body), expected);
	};
}

test('Node can use either entry point and the generated issue client stays available', () => {
	assert.equal(legacyApi, api);
	assert.equal(getIssue, generatedGetIssue);
});

test('voting sends the requested state and reads the new priority and total from the server', async () => {
	const result = { issueId: 977, upvoteCount: 5, hasUpvoted: true, priority: 'Medium' };
	expectRequest('PUT', '/api/issues/977/upvote', result, 200, jsonEquals({ hasUpvoted: true }));
	assert.deepEqual(await api.setUpvote('CF-0977', true), result);
	expectRequest('PUT', '/api/issues/977/upvote', 'Voting has closed.', 409, jsonEquals({ hasUpvoted: false }));
	await assert.rejects(api.setUpvote('CF-0977', false), /refresh/i);
});

test('my tickets use server-owned filters, ids, assignments, repair history and exact pins', async () => {
	expectRequest('GET', '/api/issues?mine=true', [
		summary({
			id: '977',
			status: 'InProgress',
			latitude: '0',
			longitude: '0',
			technicianId: 'tech-1',
			technicianName: 'Sam'
		}),
		summary({
			id: 12345,
			status: 'Resolved',
			completedAt: savedAt,
			completionNotes: 'Replaced lamp.'
		}),
		summary({ id: 1000, latitude: null, longitude: -73, locationName: 'Lupton Hall' })
	]);
	const [assigned, repaired, unpinned] = await api.getTickets({ mine: true });
	assert.equal(assigned.id, 'CF-0977');
	assert.equal(assigned.reporterId, issue.reporterId);
	assert.equal(assigned.technicianId, 'tech-1');
	assert.equal(assigned.technician, 'Sam');
	assert.equal(assigned.status, 'In progress');
	assert.deepEqual(assigned.location, { latitude: 0, longitude: 0, isApproximate: true });
	assert.equal(isOpenUnassigned(assigned), false);
	assert.equal(isOpenUnassigned(unpinned), true);
	assert.equal(repaired.id, 'CF-12345');
	assert.equal(repaired.completedAt, savedAt);
	assert.equal(repaired.completionNotes, 'Replaced lamp.');
	assert.equal(unpinned.location, null);
	assert.equal(unpinned.completedAt, undefined);
});

test('detail normalizes protected photo URLs and preserves server nulls after an unassignment', async () => {
	for (const id of [977, 'CF-977', 'CF-0977']) {
		expectRequest(
			'GET',
			'/api/issues/977',
			detail({
				assignments: [{ technicianId: 'old-id', technicianName: 'Previous assignee' }],
				photos: [photo, { ...photo, id: '10', url: '/api/issues/977/photos/10', fileName: null }],
				latitude: coords.latitude,
				longitude: coords.longitude
			})
		);
		const result = await api.getTicket(id);
		assert.equal(result.id, 'CF-0977');
		assert.equal(result.technician, null);
		assert.equal(result.technicianId, null);
		assert.deepEqual(result.location, coords);
		assert.deepEqual(result.photos, [
			{ id: 9, url: photo.url, fileName: 'walkway.png' },
			{ id: '10', url: '/api/issues/977/photos/10', fileName: 'server-generated-key.png' }
		]);
	}
	for (const bad of ['CF-1junk', 'missing', 0, '1.5', 'CF--10'])
		await assert.rejects(api.getTicket(bad), /Invalid issue id/);
});

test('create resolves exact category and building and posts the selected pin with the report', async () => {
	expectRequest('GET', '/api/categories', [
		{ id: 1, name: 'Cleaning' },
		{ id: '3', name: 'Electrical' }
	]);
	expectRequest('GET', '/api/locations', [
		{ id: '8', name: 'Lupton Hall', latitude: 10, longitude: 20 }
	]);
	expectRequest(
		'POST',
		'/api/issues',
		{ id: '977' },
		201,
		jsonEquals({
			title: input.title,
			description: '',
			categoryId: 3,
			locationId: 8,
			specificLocationDetails: null,
			latitude: coords.latitude,
			longitude: coords.longitude,
			asset: null,
			photoUrl: null,
			priority: null
		})
	);
	expectRequest(
		'GET',
		'/api/issues/977',
		detail({ latitude: coords.latitude, longitude: coords.longitude })
	);
	assert.deepEqual(
		(await api.addTicket({ ...input, building: 'Lupton Hall', location: coords })).location,
		coords
	);

	// The server subsequently cleared the pin. A repeated ID must never restore it from this browser.
	expectRequest('GET', '/api/issues/977', detail());
	assert.equal((await api.getTicket('CF-0977')).location, null);
});

test('unknown or ambiguous reference names stop creation before a report is posted', async () => {
	expectRequest('GET', '/api/categories', [{ id: 1, name: 'Cleaning' }]);
	await assert.rejects(api.addTicket(input), /category/i);
	expectRequest('GET', '/api/locations', [{ id: 8, name: 'Lupton Hall' }]);
	await assert.rejects(
		api.addTicket({ ...input, categoryId: 3, building: 'Missing' }),
		/building/i
	);
	expectRequest('GET', '/api/locations', [
		{ id: 1, name: 'Hall' },
		{ id: 8, name: 'HALL' }
	]);
	await assert.rejects(api.addTicket({ ...input, categoryId: 3, building: 'hall' }), /building/i);
	await assert.rejects(
		api.addTicket({ ...input, location: { ...coords, longitude: 181 } }),
		/coordinates/i
	);
});

test('photos upload as repeated multipart files; retry uses the previously created issue', async () => {
	const second = new File(['another photo'], 'entrance.jpg', { type: 'image/jpeg' });
	const verifyFiles = (body, headers) => {
		assert.ok(body instanceof FormData);
		assert.deepEqual(
			body.getAll('files').map((file) => file.name),
			['walkway.png', 'entrance.jpg']
		);
		assert.equal(headers.has('content-type'), false, 'Fetch must generate the multipart boundary');
	};
	expectRequest(
		'POST',
		'/api/issues',
		{ id: 977 },
		201,
		jsonEquals({
			title: input.title,
			description: '',
			categoryId: 3,
			locationId: null,
			specificLocationDetails: null,
			latitude: null,
			longitude: null,
			asset: null,
			photoUrl: null,
			priority: null
		})
	);
	expectRequest('POST', '/api/issues/977/photos', {}, 503, verifyFiles);
	await assert.rejects(
		api.addTicket({ title: input.title, categoryId: 3, files: [photoFile, second] }),
		(error) =>
			error instanceof TicketCreatedError &&
			error.ticketId === 'CF-0977' &&
			/503/.test(error.cause.message)
	);
	expectRequest('POST', '/api/issues/977/photos', [photo], 200, verifyFiles);
	await api.saveTicketPhotos({ id: 'CF-0977' }, [photoFile, second]);
	await api.saveTicketPhotos({ id: 'CF-0977' }, []);
});

test('report edits retain server coordinates and real category and building ids', async () => {
	expectRequest(
		'GET',
		'/api/issues/977',
		detail({ latitude: coords.latitude, longitude: coords.longitude })
	);
	expectRequest(
		'PUT',
		'/api/issues/977',
		undefined,
		204,
		jsonEquals({
			title: 'Broken lamp',
			description: issue.description,
			categoryId: 3,
			locationId: null,
			specificLocationDetails: null,
			asset: null,
			photoUrl: null,
			priority: null
		})
	);
	expectRequest(
		'GET',
		'/api/issues/977',
		detail({ title: 'Broken lamp', latitude: coords.latitude, longitude: coords.longitude })
	);
	assert.deepEqual((await api.updateTicket(977, { title: 'Broken lamp' })).location, coords);
});

test('management patch distinguishes an omitted field from explicit null and accepts a real directory id', async () => {
	expectRequest('GET', '/api/users/technicians', [{ id: 'tech-1', name: 'Sam' }]);
	const [tech] = await api.getTechnicians();
	expectRequest(
		'PATCH',
		'/api/issues/977/management',
		undefined,
		204,
		jsonEquals({ technicianId: tech.id, status: 'InProgress', asset: 'Lamp A' })
	);
	expectRequest(
		'GET',
		'/api/issues/977',
		detail({
			technicianId: tech.id,
			technicianName: tech.name,
			status: 'InProgress',
			asset: 'Lamp A'
		})
	);
	assert.equal(
		(
			await api.updateTicket('CF-0977', {
				technicianId: tech.id,
				status: 'In progress',
				asset: 'Lamp A'
			})
		).technician,
		'Sam'
	);
	expectRequest(
		'PATCH',
		'/api/issues/977/management',
		undefined,
		204,
		jsonEquals({ technicianId: null, status: 'Open', priority: null, asset: null })
	);
	expectRequest('GET', '/api/issues/977', detail());
	assert.equal(
		(
			await api.updateTicket(977, {
				technicianId: null,
				status: 'Open',
				priority: null,
				asset: null
			})
		).technicianId,
		null
	);
});

test('claim and release use the signed-in user and surface conflicting writes', async () => {
	for (const [method, endpoint] of [
		['claimTicket', 'claim'],
		['releaseTicket', 'release']
	]) {
		expectRequest('POST', `/api/issues/977/${endpoint}`, undefined, 204);
		expectRequest('GET', '/api/issues/977', detail());
		assert.equal((await api[method]('CF-0977')).id, 'CF-0977');
		expectRequest('POST', `/api/issues/977/${endpoint}`, {}, 409);
		await assert.rejects(api[method](977), /409/);
	}
});

test('comment writes use the session identity and detail preserves historic author roles and notes', async () => {
	const body = 'Repair completed: Replaced lamp.';
	const comment = {
		id: 1,
		issueId: 977,
		createdAt: savedAt,
		userId: 'tech-1',
		authorName: 'Sam',
		authorRole: 'Technician',
		commentText: body,
		isStaffOnly: false
	};
	expectRequest(
		'POST',
		'/api/issues/977/comments',
		comment,
		201,
		jsonEquals({ commentText: body, isStaffOnly: false })
	);
	expectRequest(
		'GET',
		'/api/issues/977',
		detail({
			comments: [
				comment,
				{ ...comment, id: 2, userId: 'old-tech', authorName: 'Former technician' },
				{ ...comment, id: 3, userId: 'archived', authorName: 'Sam', authorRole: 'You' }
			],
			status: 'Resolved',
			completionNotes: 'Replaced lamp.',
			completedAt: savedAt
		})
	);
	expectRequest('GET', '/api/users/me', profile);
	const updated = await api.addComment('CF-0977', body, 'Old demo alias', 'Technician');
	assert.equal(updated.comments[0].role, 'You');
	assert.equal(updated.comments[0].body, body);
	assert.equal(updated.comments[0].author, 'Sam');
	assert.equal(updated.comments[1].role, 'Technician');
	assert.notEqual(updated.comments[2].role, 'You');
	assert.equal(updated.completionNotes, 'Replaced lamp.');
	assert.equal(updated.completedAt, savedAt);
});

test('failed reads, writes, reference lookups and photo uploads reject', async () => {
	expectRequest('GET', '/api/issues', {}, 503);
	await assert.rejects(api.getTickets(), /503/);
	expectRequest('GET', '/api/issues/977', undefined, 404);
	await assert.rejects(api.getTicket('CF-0977'), /404/);
	expectRequest('GET', '/api/categories', undefined, 500);
	await assert.rejects(api.addTicket(input), /500/);
	expectRequest('PATCH', '/api/issues/977/management', {}, 403, jsonEquals({ priority: 'High' }));
	await assert.rejects(api.updateTicket(977, { priority: 'High' }), /403/);
	expectRequest('POST', '/api/issues/977/photos', {}, 415, (body) =>
		assert.ok(body instanceof FormData)
	);
	await assert.rejects(api.saveTicketPhotos({ id: 'CF-0977' }, [photoFile]), /415/);
	expectRequest('POST', '/api/issues/977/cancel', undefined, 204);
	await api.cancelTicket(977);
	expectRequest('DELETE', '/api/issues/977', undefined, 403);
	await assert.rejects(api.deleteTicket(977), /403/);
});

test('profile and cookie auth distinguish an anonymous session from a server failure', async () => {
	expectRequest('GET', '/api/users/me', undefined, 401);
	assert.equal(await api.getMe(), null);
	expectRequest('GET', '/api/users/me', undefined, 500);
	await assert.rejects(api.getMe(), /500/);
	const credentials = { email: 'person@example.test', password: 'sample' };
	expectRequest('POST', '/api/auth/login?useCookies=true', undefined, 401, jsonEquals(credentials));
	await assert.rejects(api.login(credentials.email, credentials.password), /401/);
	expectRequest('POST', '/api/auth/register', {}, 400, jsonEquals(credentials));
	await assert.rejects(api.register(credentials.email, credentials.password), /400/);
	for (const [errors, message] of [
		[{ PasswordRequiresDigit: ['Include a number.'], PasswordRequiresUpper: ['Include an uppercase letter.'] }, /Include a number\. Include an uppercase letter\./],
		[{ DuplicateUserName: ['Username is taken.'] }, /already exists for this email/]
	]) {
		expectRequest('POST', '/api/auth/register', { errors }, 400, jsonEquals(credentials));
		await assert.rejects(api.register(credentials.email, credentials.password), message);
	}
	expectRequest('POST', '/api/auth/logout', undefined, 204);
	await api.logout();
});
