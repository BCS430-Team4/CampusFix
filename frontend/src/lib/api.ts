import * as api from './api/generated.ts';
import type { CreateTicketInput, TicketLocation } from './types/ticket-location.ts';

export * from './api/generated.ts';
export type { CreateTicketInput, TicketLocation } from './types/ticket-location.ts';

export interface TicketComment {
	id: number;
	userId: string;
	author: string;
	role: string;
	when: string;
	body: string;
	isStaffOnly: boolean;
}

export interface TicketPhoto {
	id: number | string;
	url: string;
	fileName: string;
}

export interface Ticket {
	id: string;
	numericId: number;
	title: string;
	description: string;
	category: string;
	categoryId: number;
	building: string;
	locationId: number | null;
	room: string;
	location: TicketLocation | null;
	reporterId: string;
	reporterName: string;
	status: string;
	priority: api.IssuePriority;
	technicianId: string | null;
	technician: string | null;
	asset: string | null;
	photoUrl: string | null;
	photos: TicketPhoto[];
	upvoteCount: number;
	hasUpvoted: boolean;
	created: string;
	updated: string;
	comments: TicketComment[];
	completionNotes?: string;
	completedAt?: string;
}

export type AddTicketInput = Omit<CreateTicketInput, 'category'> &
	({ category: string; categoryId?: number } | { category?: string; categoryId: number }) & {
		locationId?: number | null;
		files?: FileList | readonly File[] | null;
	};

export interface UpdateTicketPatch {
	title?: string;
	description?: string;
	category?: string;
	categoryId?: number;
	building?: string;
	locationId?: number | null;
	room?: string;
	status?: string;
	priority?: string | null;
	technicianId?: string | null;
	/** Older forms select a display name. Resolve it through the directory before writing. */
	technician?: string | null;
	asset?: string | null;
}

export type Technician = api.TechnicianDto;

export class TicketCreatedError extends Error {
	readonly ticketId: string;

	constructor(ticketId: string, cause: unknown) {
		super(`Ticket ${ticketId} was created, but the upload or reload could not be confirmed.`, {
			cause
		});
		this.name = 'TicketCreatedError';
		this.ticketId = ticketId;
	}
}

type IssueId = string | number;
type IssueDto = api.IssueDetailDto | api.IssueSummaryDto;
const options: RequestInit = { credentials: 'include' };

function numericId(id: IssueId): number {
	const digits = String(id).replace(/^CF-/i, '');
	const value = Number(digits);
	if (!/^\d+$/.test(digits) || !Number.isSafeInteger(value) || value < 1)
		throw new Error(`Invalid issue id: ${id}`);
	return value;
}

function displayId(id: number): string {
	return `CF-${String(id).padStart(4, '0')}`;
}

export function isOpenUnassigned(ticket: Pick<Ticket, 'status' | 'technicianId'>): boolean {
	return ticket.status === 'Open' && !ticket.technicianId;
}

function requireSuccess(response: { status: number; data: unknown }): void {
	if (response.status < 200 || response.status >= 300) {
		const detail = typeof response.data === 'string' ? `: ${response.data}` : '';
		throw new Error(`CampusFix request failed (HTTP ${response.status})${detail}`);
	}
}

async function data<T>(request: Promise<{ status: number; data: T }>): Promise<T> {
	const response = await request;
	requireSuccess(response);
	return response.data;
}

function coordinate(value: unknown, limit: number): number | null {
	if (typeof value !== 'number' && (typeof value !== 'string' || !value.trim())) return null;
	const number = Number(value);
	return Number.isFinite(number) && Math.abs(number) <= limit ? number : null;
}

function asLocation(latitude: unknown, longitude: unknown): TicketLocation | null {
	const lat = coordinate(latitude, 90);
	const lon = coordinate(longitude, 180);
	return lat === null || lon === null
		? null
		: { latitude: lat, longitude: lon, isApproximate: true };
}

function formatDate(iso: string): string {
	return new Date(iso).toLocaleDateString('en-US', {
		month: 'short',
		day: 'numeric',
		year: 'numeric'
	});
}

function mapPhoto(photo: api.IssuePhotoDto): TicketPhoto {
	return {
		id: photo.id,
		url: photo.url,
		fileName: photo.fileName || photo.objectKey.split('/').pop() || 'Photo'
	};
}

function mapComment(comment: api.CommentDto, currentUserId?: string): TicketComment {
	// Imported comments can contain the old, viewer-relative role label.
	const authorRole = comment.authorRole === 'You' ? '' : (comment.authorRole ?? '');
	return {
		id: Number(comment.id),
		userId: comment.userId,
		author: comment.authorName,
		role: comment.userId === currentUserId ? 'You' : authorRole,
		when: new Date(comment.createdAt).toLocaleString('en-US', {
			month: 'short',
			day: 'numeric',
			hour: 'numeric',
			minute: '2-digit'
		}),
		body: comment.commentText,
		isStaffOnly: comment.isStaffOnly
	};
}

function mapTicket(issue: IssueDto, currentUserId?: string): Ticket {
	const id = numericId(issue.id);
	if (!issue.status) throw new Error(`Missing status for issue ${id}.`);
	return {
		id: displayId(id),
		numericId: id,
		title: issue.title,
		description: issue.description,
		category: issue.categoryName,
		categoryId: Number(issue.categoryId),
		building: issue.locationName ?? 'Not specified',
		locationId: issue.locationId == null ? null : Number(issue.locationId),
		room: issue.specificLocationDetails ?? 'Not specified',
		location: asLocation(issue.latitude, issue.longitude),
		reporterId: issue.reporterId,
		reporterName: issue.reporterName,
		status: issue.status === 'InProgress' ? 'In progress' : issue.status,
		priority: issue.priority,
		technicianId: issue.technicianId,
		technician: issue.technicianName,
		asset: issue.asset,
		photoUrl: issue.photoUrl,
		photos: 'photos' in issue ? issue.photos.map(mapPhoto) : [],
		upvoteCount: Number(issue.upvoteCount),
		hasUpvoted: issue.hasUpvoted,
		created: formatDate(issue.createdAt),
		updated: formatDate(issue.updatedAt),
		comments:
			'comments' in issue
				? issue.comments.map((comment) => mapComment(comment, currentUserId))
				: [],
		completionNotes: issue.completionNotes ?? undefined,
		completedAt: issue.completedAt ?? undefined
	};
}

async function getMe(): Promise<api.UserProfileDto | null> {
	const result = await api.getMyProfile(options);
	if (Number(result.status) === 401) return null;
	requireSuccess(result);
	return result.data;
}

async function getTicket(id: IssueId): Promise<Ticket> {
	const issue = await data(api.getIssue(numericId(id), options));
	const profile = issue.comments.length ? await getMe() : null;
	return mapTicket(issue, profile?.id);
}

function getCategories() {
	return data(api.getCategories(options));
}
function getLocations() {
	return data(api.getLocations(options));
}
function getTechnicians(): Promise<Technician[]> {
	return data(api.getTechnicians(options));
}

function findNamed<T extends { name: string }>(items: T[], name: string, field: string): T {
	const normalized = name.trim().toLowerCase();
	const matches = items.filter((item) => item.name.trim().toLowerCase() === normalized);
	if (matches.length !== 1) throw new Error(`Choose a valid, unique ${field}: ${name}`);
	return matches[0];
}

async function categoryId(id: number | undefined, name?: string): Promise<number> {
	if (id !== undefined) return id;
	if (!name?.trim()) throw new Error('Choose a category.');
	return Number(findNamed(await getCategories(), name, 'category').id);
}

async function locationId(id: number | null | undefined, name?: string): Promise<number | null> {
	if (id !== undefined) return id;
	if (!name?.trim()) return null;
	return Number(findNamed(await getLocations(), name, 'building').id);
}

async function saveTicketPhotos(
	ticket: Pick<Ticket, 'id'>,
	files: FileList | readonly File[]
): Promise<void> {
	if (files.length)
		await data(api.uploadIssuePhotos(numericId(ticket.id), { files: Array.from(files) }, options));
}

async function addTicket(input: AddTicketInput): Promise<Ticket> {
	const location = input.location;
	if (location && !asLocation(location.latitude, location.longitude))
		throw new Error('Invalid map coordinates.');
	const [category, building] = await Promise.all([
		categoryId(input.categoryId, input.category),
		locationId(input.locationId, input.building)
	]);
	const body = {
		title: input.title,
		description: input.description ?? '',
		categoryId: category,
		locationId: building,
		specificLocationDetails: input.room?.trim() || null,
		latitude: location?.latitude ?? null,
		longitude: location?.longitude ?? null,
		asset: null,
		photoUrl: null,
		priority: null
	};
	const created = await data(api.createIssue(body, options));
	const id = numericId(created.id);
	try {
		if (input.files?.length) await saveTicketPhotos({ id: displayId(id) }, input.files);
		return await getTicket(id);
	} catch (error) {
		throw new TicketCreatedError(displayId(id), error);
	}
}

async function managementPatch(
	patch: UpdateTicketPatch
): Promise<api.UpdateIssueManagementRequest> {
	const result: api.UpdateIssueManagementRequest = {};
	if (patch.priority !== undefined) {
		const priority = patch.priority;
		if (priority !== null && !Object.hasOwn(api.IssuePriority, priority))
			throw new Error('Choose a valid priority.');
		result.priority = priority as api.IssuePriority;
	}
	if (patch.status !== undefined) {
		const status = patch.status === 'In progress' ? 'InProgress' : patch.status;
		if (!Object.hasOwn(api.IssueStatus, status)) throw new Error('Choose a valid status.');
		result.status = status as api.IssueStatus;
	}
	if (patch.asset !== undefined) result.asset = patch.asset;
	if (patch.technicianId !== undefined) result.technicianId = patch.technicianId;
	else if (patch.technician !== undefined) {
		result.technicianId = patch.technician?.trim()
			? findNamed(await getTechnicians(), patch.technician, 'technician').id
			: null;
	}
	return result;
}

async function updateTicket(id: IssueId, patch: UpdateTicketPatch): Promise<Ticket> {
	const issueId = numericId(id);
	const management = await managementPatch(patch);
	if (
		patch.title !== undefined ||
		patch.description !== undefined ||
		patch.room !== undefined ||
		patch.category !== undefined ||
		patch.categoryId !== undefined ||
		patch.building !== undefined ||
		patch.locationId !== undefined
	) {
		const existing = await data(api.getIssue(issueId, options));
		const body = {
			title: patch.title ?? existing.title,
			description: patch.description ?? existing.description,
			categoryId:
				patch.categoryId === undefined && patch.category === undefined
					? existing.categoryId
					: await categoryId(patch.categoryId, patch.category),
			locationId:
				patch.locationId === undefined && patch.building === undefined
					? existing.locationId
					: await locationId(patch.locationId, patch.building),
			specificLocationDetails:
				patch.room === undefined ? existing.specificLocationDetails : patch.room.trim() || null,
			asset: existing.asset,
			photoUrl: existing.photoUrl,
			priority: existing.priority
		};
		await data(api.updateIssue(issueId, body, options));
	}
	if (Object.keys(management).length)
		await data(api.updateIssueManagement(issueId, management, options));
	return getTicket(issueId);
}

function addComment(id: IssueId, body: string, isStaffOnly?: boolean): Promise<Ticket>;
// Earlier pages supplied display-only author and role arguments. The server authenticates authors.
function addComment(id: IssueId, body: string, author: string, role?: string): Promise<Ticket>;
async function addComment(
	id: IssueId,
	body: string,
	staffOnlyOrAuthor?: boolean | string
): Promise<Ticket> {
	const issueId = numericId(id);
	await data(
		api.createIssueComment(
			issueId,
			{ commentText: body, isStaffOnly: staffOnlyOrAuthor === true },
			options
		)
	);
	return getTicket(issueId);
}

export const CampusFixAPI = {
	async getCampusReport(id: string) {
		const report = await data(api.getCampusReportDetail(numericId(id), options));
		return {
			...report,
			id: displayId(numericId(report.id)),
			status: report.status === 'InProgress' ? 'In progress' : report.status ?? '',
			location: asLocation(report.latitude, report.longitude),
			created: formatDate(report.createdAt),
			updated: formatDate(report.updatedAt),
			building: report.building ?? 'Not specified',
			room: report.room ?? 'Not specified',
			upvoteCount: Number(report.upvoteCount)
		};
	},
	async setUpvote(id: string, hasUpvoted: boolean) {
		const result = await api.setIssueUpvote(numericId(id), { hasUpvoted }, options);
		if (Number(result.status) === 409) throw new Error('The report changed. Refresh to see its current status.');
		requireSuccess(result);
		return { ...result.data, upvoteCount: Number(result.data.upvoteCount) };
	},
	async getCampusMapReports() {
		const reports = await data(api.getCampusMapReports(options));
		return reports.map(report => ({
			id: displayId(numericId(report.id)),
			title: report.title,
			category: report.category,
			status: report.status === 'InProgress' ? 'In progress' : report.status ?? '',
			building: report.building ?? 'Not specified',
			room: report.room ?? 'Not specified',
			location: asLocation(report.latitude, report.longitude),
			isMine: report.isMine
		}));
	},
	getTicket,
	addTicket,
	updateTicket,
	saveTicketPhotos,
	getCategories,
	getLocations,
	getTechnicians,
	async findTechnicianCandidate(email: string): Promise<api.TechnicianCandidateDto> {
		const result = await api.findTechnicianCandidate({ email: email.trim() }, options);
		if (result.status === 404) throw new Error('No account uses that email. Ask the student to sign up first.');
		if (result.status === 409) throw new Error(result.data);
		requireSuccess(result);
		return result.data;
	},
	async promoteTechnician(id: string): Promise<Technician> {
		const result = await api.promoteTechnician(id, options);
		if (result.status === 404) throw new Error('This account no longer exists.');
		if (result.status === 409) throw new Error(result.data);
		requireSuccess(result);
		return result.data;
	},
	getMe,
	async getTickets(params?: api.GetIssuesParams): Promise<Ticket[]> {
		const issues = await data(api.getIssues(params, options));
		return issues.map((issue) => mapTicket(issue));
	},
	async claimTicket(id: IssueId): Promise<Ticket> {
		const issueId = numericId(id);
		await data(api.claimIssue(issueId, options));
		return getTicket(issueId);
	},
	async releaseTicket(id: IssueId): Promise<Ticket> {
		const issueId = numericId(id);
		await data(api.releaseIssue(issueId, options));
		return getTicket(issueId);
	},
	async cancelTicket(id: IssueId): Promise<void> {
		await data(api.cancelIssue(numericId(id), options));
	},
	async deleteTicket(id: IssueId): Promise<void> {
		await data(api.deleteIssue(numericId(id), options));
	},
	async getComments(id: IssueId): Promise<TicketComment[]> {
		return (await getTicket(id)).comments;
	},
	addComment,
	async deleteComment(id: IssueId, commentId: number): Promise<void> {
		await data(api.deleteIssueComment(numericId(id), commentId, options));
	},
	toggleUpvote(id: IssueId) {
		return data(api.toggleUpvote(numericId(id), options));
	},
	getDepartments() {
		return data(api.getDepartments(options));
	},
	async login(email: string, password: string) {
		const result = await api.postApiAuthLogin({ email, password }, { useCookies: true }, options);
		requireSuccess(result);
		return result;
	},
	async register(email: string, password: string) {
		const result = await api.postApiAuthRegister({ email, password }, options);
		if (result.status === 400 && result.data?.errors) {
			const errors = result.data.errors;
			if (errors.DuplicateUserName || errors.DuplicateEmail)
				throw new Error('An account already exists for this email. Log in to continue.');
			const messages = Object.values(errors).flat().filter(Boolean);
			if (messages.length) throw new Error(messages.join(' '));
		}
		requireSuccess(result);
		return result;
	},
	async generateRecoveryCode(currentPassword: string): Promise<string> {
        const result = await api.generateRecoveryCode({ currentPassword }, options);
        if (result.status === 400) throw new Error(result.data);
        requireSuccess(result);
        return (result.data as api.RecoveryCodeResponse).recoveryCode;
    },
    async recoverPassword(email: string, recoveryCode: string, newPassword: string): Promise<string> {
        const result = await api.recoverPasswordWithCode({ email, recoveryCode, newPassword }, options);
        if (result.status === 400) {
            const problem = result.data as { errors?: Record<string, string[]> } | string;
            if (typeof problem === 'string') throw new Error(problem);
            if (problem.errors) throw new Error(Object.values(problem.errors).flat().join(' '));
        }
        requireSuccess(result);
        return (result.data as api.RecoveryCodeResponse).recoveryCode;
    },
	async logout(): Promise<void> {
		await data(api.logout(options));
	}
};
