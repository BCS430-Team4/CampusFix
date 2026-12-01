import type { Technician, Ticket, UpdateTicketPatch } from './api';

export const TICKET_URGENCY_LEVELS: readonly string[] = ['Low', 'Medium', 'High'];
export type AdminTicketChanges = Pick<UpdateTicketPatch, 'technicianId' | 'priority'>;

export function assignedTechnicians(tickets: readonly Ticket[]): Technician[] {
	const choices = new Map<string, string>();
	for (const ticket of tickets) {
		if (ticket.technicianId) choices.set(ticket.technicianId, ticket.technician || ticket.technicianId);
	}
	return Array.from(choices, ([id, name]) => ({ id, name })).sort((a, b) => a.name.localeCompare(b.name));
}

export function buildAdminTicketPatch(
	ticket: Pick<Ticket, 'status' | 'technicianId' | 'priority'>,
	changes: AdminTicketChanges,
	directory: readonly Technician[]
): UpdateTicketPatch {
	if (['Resolved', 'Closed'].includes(ticket.status)) {
		throw new Error('This ticket is already finished. Reload to see its repair history.');
	}

	const patch: UpdateTicketPatch = {};
	if (changes.technicianId !== undefined) {
		const technician = changes.technicianId?.trim() || null;
		if (technician && technician !== ticket.technicianId && !directory.some((entry) => entry.id === technician)) {
			throw new Error('Choose an available technician.');
		}
		if (technician !== ticket.technicianId) {
			if (!technician && ticket.status === 'In progress') {
				throw new Error(
					'This repair is in progress. Assign another technician instead of unassigning it.'
				);
			}
			patch.technicianId = technician;
			if (technician && ticket.status === 'Open') patch.status = 'Assigned';
			if (!technician && ticket.status === 'Assigned') patch.status = 'Open';
		}
	}
	if (changes.priority !== undefined) {
		const priority = changes.priority || null;
		if (priority && !TICKET_URGENCY_LEVELS.includes(priority)) {
			throw new Error('Choose Low, Medium, High, or no urgency.');
		}
		if (priority !== ticket.priority) patch.priority = priority;
	}
	return patch;
}
