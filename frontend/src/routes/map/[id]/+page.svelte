<script lang="ts">
	import Topbar from '$lib/components/Topbar.svelte';
	import TicketSummary from '$lib/components/TicketSummary.svelte';
	import TicketPhotos from '$lib/components/TicketPhotos.svelte';
	import TicketVote from '$lib/components/TicketVote.svelte';
	import type { PageProps } from './$types';
	let { data }: PageProps = $props();
	let report = $derived(data.report);
</script>

<svelte:head><title>{report.title} | CampusFix</title></svelte:head>
<Topbar title={report.title} idLabel={report.id} backHref="/map" />
<main class="content">
	<TicketSummary ticket={report} />
	<TicketVote ticket={report} onvote={(vote) => { report = { ...report, ...vote }; }} />
	<TicketPhotos ticket={report} />
</main>
