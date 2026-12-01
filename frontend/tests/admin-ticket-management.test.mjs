import assert from 'node:assert/strict';
import { test } from 'node:test';
import { buildAdminTicketPatch } from '../src/lib/admin-tickets.ts';

const directory = [{ id: 'tech-1', name: 'J. Delgado' }, { id: 'tech-2', name: 'M. Torres' }];
const buildPatch = (ticket, changes) => buildAdminTicketPatch(ticket, changes, directory);
const ticket = (patch = {}) => ({
	id: 'CF-admin-test',
	status: 'Open',
	technicianId: null,
	priority: null,
	...patch
});

test('assigning Delgado moves an open report into the technician queue', () => {
	assert.deepEqual(buildPatch(ticket(), { technicianId: 'tech-1', priority: 'High' }), {
		technicianId: 'tech-1',
		status: 'Assigned',
		priority: 'High'
	});
});

test('changing urgency preserves the existing technician and repair progress', () => {
	assert.deepEqual(
		buildPatch(ticket({ status: 'In progress', technicianId: 'tech-2' }), { priority: 'Low' }),
		{ priority: 'Low' }
	);
});

test('reassigning an active repair preserves its progress', () => {
	assert.deepEqual(
		buildPatch(ticket({ status: 'In progress', technicianId: 'tech-2' }), {
			technicianId: 'tech-1'
		}),
		{ technicianId: 'tech-1' }
	);
});

test('unassigning a queued ticket returns it to Open and allows clearing urgency', () => {
	assert.deepEqual(
		buildPatch(ticket({ status: 'Assigned', technicianId: 'tech-1', priority: 'High' }), {
			technicianId: null,
			priority: null
		}),
		{ technicianId: null, status: 'Open', priority: null }
	);
});

test('a repair in progress cannot lose its technician', () => {
	assert.throws(
		() =>
			buildPatch(ticket({ status: 'In progress', technicianId: 'tech-1' }), { technicianId: null }),
		/assign another technician/i
	);
});

test('finished tickets retain their assignment and history', () => {
	for (const status of ['Resolved', 'Closed']) {
		assert.throws(
			() => buildPatch(ticket({ status }), { technicianId: 'tech-1', priority: 'High' }),
			/finished/i
		);
	}
});

test('unknown technician names and unsupported urgency levels are rejected', () => {
	assert.throws(() => buildPatch(ticket(), { technicianId: 'Unknown technician' }), /technician/i);
	assert.throws(() => buildPatch(ticket(), { priority: 'Critical' }), /urgency/i);
});

test('unchanged selections do not generate a database update', () => {
	assert.deepEqual(
		buildPatch(ticket({ status: 'Assigned', technicianId: 'tech-1', priority: 'Medium' }), {
			technicianId: 'tech-1',
			priority: 'Medium'
		}),
		{}
	);
});
