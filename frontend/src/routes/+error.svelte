<script>
	import { page } from '$app/state';
	import { resolve } from '$app/paths';
	import { DASHBOARDS } from '$lib/demo-access';
	const role = $derived(page.data.role);
</script>

<main class="content">
	<div class="empty-state">
		{page.status}: {page.error?.message || 'Something went wrong.'}
		<a href={resolve(role ? DASHBOARDS[role] : '/login')}
			>{role ? 'Go to dashboard' : 'Log in'}</a
		>
	</div>
</main>