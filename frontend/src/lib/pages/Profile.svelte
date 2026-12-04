<script lang="ts">
  import { page } from '$app/state';
	import { CampusFixAPI, type Ticket } from '../api';
	import { onMount } from 'svelte';
	import { logout } from '$lib/demo-session';
	let { notify }: { notify: (text: string) => void } = $props();
	let tickets = $state<Ticket[]>([]);
	let loading = $state(true);
	let error = $state('');
	const active = $derived(
		tickets.filter((t) => ['Open', 'Assigned', 'In progress'].includes(t.status)).length
	);
	const resolved = $derived(
		tickets.filter((t) => ['Resolved', 'Closed'].includes(t.status)).length
	);
	onMount(async () => {
		try {
			tickets = (await CampusFixAPI.getTickets()).filter((ticket) => ticket.reporterId === page.data.profile?.id);
		} catch {
			error = 'Unable to load your ticket statistics. Please refresh and try again.';
		} finally {
			loading = false;
		}
	});
</script>

<div style="display:flex;align-items:center;gap:14px;margin-bottom:22px;">
	<div class="profile-avatar">{page.data.initials}</div>
	<div>
		<div class="headline" style="font-size:19px;">{page.data.displayName}</div>
		<div class="muted" style="font-size:12px;">{page.data.profile?.email} · {page.data.role}</div>
	</div>
</div>
{#if loading}<div class="empty-state" role="status">Loading ticket statistics…</div>
{:else if error}<div class="notice-box" role="alert">{error}</div>
{:else}<div class="stat-grid">
		<div class="stat-card">
			<div class="stat-num">{tickets.length}</div>
			<div class="stat-label">Tickets filed</div>
		</div>
		<div class="stat-card">
			<div class="stat-num">{active}</div>
			<div class="stat-label">Active</div>
		</div>
		<div class="stat-card">
			<div class="stat-num">{resolved}</div>
			<div class="stat-label">Resolved</div>
		</div>
	</div>{/if}
<h2 class="section-title">Account details</h2>
<div style="margin-bottom:22px;">
	{#each [['Name', page.data.displayName], ['Email', page.data.profile?.email], ['Role', page.data.role], ['Member since', new Date(page.data.profile?.createdAt).toLocaleDateString()]] as [label, value] (label)}
		<div class="profile-row"><span class="secondary-text">{label}</span><span>{value}</span></div>
	{/each}
</div>


<button class="btn-text-danger" type="button" onclick={() => logout(notify)}>Log out</button>
<a class="btn-text-recovery" href="/recovery-code">Manage recovery code</a>
