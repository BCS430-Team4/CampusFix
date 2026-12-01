<script lang="ts">
	import { CampusFixAPI, type Ticket } from '$lib/api';

	type Vote = Pick<Ticket, 'priority' | 'hasUpvoted' | 'upvoteCount'>;
	let { ticket, onvote, disabled = false }: {
		ticket: Vote & Pick<Ticket, 'id' | 'status'>;
		onvote: (vote: Vote) => void;
		disabled?: boolean;
	} = $props();
	let saving = $state(false);
	let error = $state('');
	let active = $derived(['Open', 'Assigned', 'In progress'].includes(ticket.status));

	async function vote() {
		if (disabled || saving || !active) return;
		saving = true;
		error = '';
		try {
			const result = await CampusFixAPI.setUpvote(ticket.id, !ticket.hasUpvoted);
			onvote({ priority: result.priority, hasUpvoted: result.hasUpvoted, upvoteCount: result.upvoteCount });
		} catch (cause) {
			error = cause instanceof Error ? cause.message : 'Unable to save your vote. Please retry.';
		} finally {
			saving = false;
		}
	}
</script>

<div class="votes">
	<span aria-live="polite">{ticket.upvoteCount} {ticket.upvoteCount === 1 ? 'upvote' : 'upvotes'}</span>
	{#if active}
		<button type="button" class="btn-secondary" aria-pressed={ticket.hasUpvoted}
			disabled={saving || disabled} onclick={vote}>{ticket.hasUpvoted ? 'Remove upvote' : 'Upvote'}</button>
	{/if}
</div>
{#if error}<p role="alert">{error}</p>{/if}

<style>
	.votes { display: flex; align-items: center; gap: 12px; margin-block: 16px; }
	.votes button { width: auto; padding-inline: 16px; }
	.votes button[aria-pressed=true] { background: var(--green); color: white; }
</style>
