<script lang="ts">
    import { goto } from '$app/navigation';
    import { resolve } from '$app/paths';
    import { page } from '$app/state';
    import { CampusFixAPI } from '$lib/api';
    import { takePendingRecoveryCode } from '$lib/recovery-session';
    import { DASHBOARDS } from '$lib/demo-access';
    import RecoveryCode from '$lib/components/RecoveryCode.svelte';
    let password = $state('');
    let code = $state(takePendingRecoveryCode());
    let error = $state('');
    let busy = $state(false);
    async function submit(event: SubmitEvent) {
        event.preventDefault(); if (busy) return;
        busy = true; error = '';
        try { code = await CampusFixAPI.generateRecoveryCode(password); password = ''; }
        catch (cause) { error = cause instanceof Error ? cause.message : 'Unable to create a code.'; }
        finally { busy = false; }
    }
</script>
<svelte:head><title>Account recovery | CampusFix</title></svelte:head>
<main class="recovery-page"><div class="recovery-panel">
    <a href={resolve('/')}>CampusFix</a>
    <h1>Account recovery</h1>
    {#if code}
        <RecoveryCode {code} oncontinue={() => goto(resolve(DASHBOARDS[page.data.role ?? 'Student']))} />
    {:else if page.data.profile}
        <p>Create a recovery code to save in case you forget your password. Creating a new code replaces your previous one.</p>
        {#if error}<p role="alert" class="notice-box">{error}</p>{/if}
        <form onsubmit={submit} aria-busy={busy}>
            <label for="current-password">Current password</label>
            <input id="current-password" type="password" required autocomplete="current-password" bind:value={password} />
            <button class="btn-primary" disabled={busy}>{busy ? 'Creating�' : 'Create recovery code'}</button>
        </form>
    {:else}
        <p>Sign in to create a recovery code for your account.</p><a href={resolve('/login')}>Log in</a>
    {/if}
</div></main>
<style>
    .recovery-page { min-height: 80vh; padding: 36px 20px; display: grid; place-items: center; background: #f2f6f1; }
    .recovery-panel { width: 100%; max-width: 620px; background: white; padding: clamp(24px, 5vw, 44px); border: 1px solid #d7dfd7; border-radius: 18px; }
    h1 { color: #004d46; margin: 24px 0 12px; }
    p { line-height: 1.6; }
    form { display: grid; gap: 12px; }
    input { width: 100%; box-sizing: border-box; padding: 13px; border: 1px solid #b8c8bf; border-radius: 8px; }

    a { color: #005b4b; }
</style>
