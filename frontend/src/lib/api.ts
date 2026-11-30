export * from './api/generated';

import {
  cancelIssue,
  createIssue,
  createIssueComment,
  getCategories,
  getDepartments,
  getIssue,
  getIssues,
  getLocations,
  getMyProfile,
  postApiAuthLogin,
  postApiAuthRegister,
  toggleUpvote,
  updateIssue,
  updateIssueStatus,
  uploadIssuePhotos,
  type CategoryDto,
  type DepartmentDto,
  type GetIssuesParams,
  type IssueDetailDto,
  type IssuePhotoDto,
  type IssuePriority,
  type IssueStatus,
  type IssueSummaryDto,
  type LocationDto,
  type UserProfileDto
} from './api/generated';

export interface TicketComment {
  id: number;
  author: string;
  role: string;
  when: string;
  body: string;
  isStaffOnly: boolean;
}

export interface Ticket {
  id: string;
  numericId: number;
  title: string;
  category: string;
  categoryId: number;
  building: string;
  locationId: number | null;
  room: string;
  description: string;
  status: string;
  priority: string | null;
  technician: string | null;
  asset: string | null;
  photoUrl: string | null;
  photos: IssuePhotoDto[];
  upvoteCount: number;
  hasUpvoted: boolean;
  created: string;
  updated: string;
  comments: TicketComment[];
}

export interface AddTicketInput {
  title: string;
  description?: string;
  category: string;
  building?: string;
  room?: string;
  files?: FileList | File[] | null;
}

export interface UpdateTicketPatch {
  title?: string;
  description?: string;
  categoryId?: number;
  locationId?: number | null;
  room?: string;
  status?: string;
  priority?: IssuePriority;
}

const REQUEST_OPTS: RequestInit = { credentials: 'include' };

function formatIssueId(id: number | string): string {
  return `CF-${id}`;
}

function parseIssueId(id: string | number): number {
  if (typeof id === 'number') return id;
  const cleaned = id.replace(/^CF-/i, '');
  const parsed = Number.parseInt(cleaned, 10);
  if (Number.isNaN(parsed)) {
    throw new Error(`Invalid issue id: ${id}`);
  }
  return parsed;
}

function formatStatus(status: IssueStatus): string {
  if (status === 'InProgress') return 'In progress';
  return status ?? 'Open';
}

function parseStatus(status: string): IssueStatus {
  if (status === 'In progress') return 'InProgress';
  return status as IssueStatus;
}

function formatDate(iso: string): string {
  return new Date(iso).toLocaleDateString('en-US', {
    month: 'short',
    day: 'numeric',
    year: 'numeric'
  });
}

function formatDateTime(iso: string): string {
  return new Date(iso).toLocaleString('en-US', {
    month: 'short',
    day: 'numeric',
    hour: 'numeric',
    minute: '2-digit'
  });
}

function mapSummaryToTicket(dto: IssueSummaryDto): Ticket {
  const numericId = Number(dto.id);
  return {
    id: formatIssueId(numericId),
    numericId,
    title: dto.title,
    category: dto.categoryName,
    categoryId: Number(dto.categoryId),
    building: dto.locationName ?? 'Not specified',
    locationId: dto.locationId !== null ? Number(dto.locationId) : null,
    room: dto.specificLocationDetails ?? 'Not specified',
    description: dto.description,
    status: formatStatus(dto.status),
    priority: dto.priority ?? null,
    technician: null,
    asset: dto.asset ?? null,
    photoUrl: dto.photoUrl ?? null,
    photos: [],
    upvoteCount: Number(dto.upvoteCount),
    hasUpvoted: dto.hasUpvoted,
    created: formatDate(dto.createdAt),
    updated: formatDate(dto.updatedAt),
    comments: []
  };
}

function mapDetailToTicket(dto: IssueDetailDto, currentUserId?: string): Ticket {
  const numericId = Number(dto.id);
  const latestAssignment = dto.assignments[0];

  return {
    id: formatIssueId(numericId),
    numericId,
    title: dto.title,
    category: dto.categoryName,
    categoryId: Number(dto.categoryId),
    building: dto.locationName ?? 'Not specified',
    locationId: dto.locationId !== null ? Number(dto.locationId) : null,
    room: dto.specificLocationDetails ?? 'Not specified',
    description: dto.description,
    status: formatStatus(dto.status),
    priority: dto.priority ?? null,
    technician: latestAssignment?.technicianName ?? null,
    asset: dto.asset ?? null,
    photoUrl: dto.photoUrl ?? null,
    photos: dto.photos,
    upvoteCount: Number(dto.upvoteCount),
    hasUpvoted: dto.hasUpvoted,
    created: formatDate(dto.createdAt),
    updated: formatDate(dto.updatedAt),
    comments: dto.comments.map(c => ({
      id: Number(c.id),
      author: c.authorName,
      role: currentUserId && c.userId === currentUserId ? 'You' : c.isStaffOnly ? 'Staff' : 'Reporter',
      when: formatDateTime(c.createdAt),
      body: c.commentText,
      isStaffOnly: c.isStaffOnly
    }))
  };
}

export const CampusFixAPI = {
  async getTickets(params?: GetIssuesParams): Promise<Ticket[]> {
    const res = await getIssues(params, REQUEST_OPTS);
    if (res.status !== 200) return [];
    return res.data.map(mapSummaryToTicket);
  },

  async getTicket(id: string | number): Promise<Ticket | null> {
    const numericId = parseIssueId(id);
    const [issueRes, profileRes] = await Promise.all([
      getIssue(numericId, REQUEST_OPTS),
      getMyProfile(REQUEST_OPTS).catch(() => null)
    ]);
    if (issueRes.status !== 200) return null;
    const currentUserId = profileRes?.status === 200 ? profileRes.data.id : undefined;
    return mapDetailToTicket(issueRes.data, currentUserId);
  },

  async addTicket(input: AddTicketInput): Promise<Ticket> {
    const [catsRes, locsRes] = await Promise.all([
      getCategories(REQUEST_OPTS),
      getLocations(REQUEST_OPTS)
    ]);

    const categories: CategoryDto[] = catsRes.status === 200 ? catsRes.data : [];
    const locations: LocationDto[] = locsRes.status === 200 ? locsRes.data : [];

    const matchedCategory =
      categories.find(c => c.name.toLowerCase() === input.category.toLowerCase()) ?? categories[0];
    if (!matchedCategory) {
      throw new Error('No categories available on the server.');
    }

    const matchedLocation = input.building
      ? locations.find(l => l.name.toLowerCase() === input.building!.toLowerCase()) ?? null
      : null;

    const createRes = await createIssue(
      {
        title: input.title,
        description: input.description ?? '',
        categoryId: Number(matchedCategory.id),
        locationId: matchedLocation ? Number(matchedLocation.id) : null,
        specificLocationDetails: input.room || null,
        asset: null,
        photoUrl: null,
        priority: null
      },
      REQUEST_OPTS
    );

    if (createRes.status !== 201) {
      throw new Error('Failed to create ticket.');
    }

    const createdId = Number((createRes.data as { id?: number } | undefined)?.id ?? 0);

    if (createdId > 0 && input.files && input.files.length > 0) {
      const fileArray = Array.from(input.files);
      await uploadIssuePhotos(createdId, { files: fileArray }, REQUEST_OPTS);
    }

    const created = await this.getTicket(createdId);
    if (!created) {
      throw new Error('Ticket created but could not be loaded.');
    }
    return created;
  },

  async updateTicket(id: string | number, patch: UpdateTicketPatch): Promise<Ticket | null> {
    const numericId = parseIssueId(id);
    const existingRes = await getIssue(numericId, REQUEST_OPTS);
    if (existingRes.status !== 200) return null;
    const existing = existingRes.data;

    if (patch.status && patch.status !== formatStatus(existing.status)) {
      await updateIssueStatus(numericId, { status: parseStatus(patch.status) }, REQUEST_OPTS);
    }

    if (
      patch.title !== undefined ||
      patch.description !== undefined ||
      patch.categoryId !== undefined ||
      patch.locationId !== undefined ||
      patch.room !== undefined ||
      patch.priority !== undefined
    ) {
      await updateIssue(
        numericId,
        {
          title: patch.title ?? existing.title,
          description: patch.description ?? existing.description,
          categoryId: patch.categoryId ?? Number(existing.categoryId),
          locationId: patch.locationId !== undefined ? patch.locationId : (existing.locationId !== null ? Number(existing.locationId) : null),
          specificLocationDetails: patch.room ?? existing.specificLocationDetails,
          asset: existing.asset,
          photoUrl: existing.photoUrl,
          priority: patch.priority ?? existing.priority
        },
        REQUEST_OPTS
      );
    }

    return this.getTicket(numericId);
  },

  async cancelTicket(id: string | number): Promise<void> {
    const numericId = parseIssueId(id);
    await cancelIssue(numericId, REQUEST_OPTS);
  },

  async addComment(id: string | number, body: string, isStaffOnly = false): Promise<Ticket | null> {
    const numericId = parseIssueId(id);
    await createIssueComment(numericId, { commentText: body, isStaffOnly }, REQUEST_OPTS);
    return this.getTicket(numericId);
  },

  async toggleUpvote(id: string | number) {
    const numericId = parseIssueId(id);
    const res = await toggleUpvote(numericId, REQUEST_OPTS);
    return res.status === 200 ? res.data : null;
  },

  async getCategories(): Promise<CategoryDto[]> {
    const res = await getCategories(REQUEST_OPTS);
    return res.status === 200 ? res.data : [];
  },

  async getLocations(): Promise<LocationDto[]> {
    const res = await getLocations(REQUEST_OPTS);
    return res.status === 200 ? res.data : [];
  },

  async getDepartments(): Promise<DepartmentDto[]> {
    const res = await getDepartments(REQUEST_OPTS);
    return res.status === 200 ? res.data : [];
  },

  async getMe(): Promise<UserProfileDto | null> {
    const res = await getMyProfile(REQUEST_OPTS);
    return res.status === 200 ? res.data : null;
  },

  async login(email: string, password: string) {
    return postApiAuthLogin({ email, password }, { useCookies: true }, REQUEST_OPTS);
  },

  async register(email: string, password: string) {
    return postApiAuthRegister({ email, password }, REQUEST_OPTS);
  }
};
