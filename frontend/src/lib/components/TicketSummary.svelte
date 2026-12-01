<script lang="ts">
 import type { Ticket } from '$lib/api';
 import { STATUS_COLOR } from '../shared.js';
 let { ticket }: { ticket: Pick<Ticket, 'status' | 'priority' | 'category' | 'building' | 'room' | 'technician' | 'asset' | 'created' | 'updated' | 'location' | 'description'> } = $props();
 let colors = $derived(STATUS_COLOR[ticket.status as keyof typeof STATUS_COLOR] || STATUS_COLOR.Open);
</script>

<div style="margin-bottom:18px;">
			<span class="status-badge" style:color={colors[0]} style:background={colors[1]}
				>{ticket.status}</span
			>
			{#if ticket.priority}<span
					class="status-badge"
					style="color:var(--warning);background:var(--warning-bg);margin-left:8px;"
					>{ticket.priority} priority</span
				>{/if}
		</div>
		<div class="meta-grid">
			<div>
				<div class="k">Category</div>
				<div class="v">{ticket.category}</div>
			</div>
			<div>
				<div class="k">Location</div>
				<div class="v">{ticket.building} · {ticket.room}</div>
			</div>
			<div>
				<div class="k">Assigned technician</div>
				<div class="v">{ticket.technician || 'Not yet assigned'}</div>
			</div>
			<div>
				<div class="k">Associated asset</div>
				<div class="v">{ticket.asset || '—'}</div>
			</div>
			<div>
				<div class="k">Created</div>
				<div class="v">{ticket.created}</div>
			</div>
			<div>
				<div class="k">Last updated</div>
				<div class="v">{ticket.updated}</div>
			</div>
		</div>
		<h2 class="section-title">Description</h2>
		{#if ticket.location}<p class="notice-box">
				Reported map location · {ticket.location.latitude.toFixed(6)}, {ticket.location.longitude.toFixed(6)}
			</p>{/if}
		<div
			class="secondary-text"
			style="font-size:13px;line-height:1.5;margin-bottom:20px;white-space:pre-wrap;"
		>
			{ticket.description || 'No description provided.'}
		</div>
