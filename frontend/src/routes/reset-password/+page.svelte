<script lang="ts">
    import { goto } from '$app/navigation';
    import { resolve } from '$app/paths';
    import { CampusFixAPI } from '$lib/api';
    import RecoveryCode from '$lib/components/RecoveryCode.svelte';
    let email = $state('');
    let code = $state('');
    let password = $state('');
    let confirm = $state('');
    let replacement = $state('');
    let error = $state('');
    let busy = $state(false);
    async function submit(event: SubmitEvent) {
        event.preventDefault();
        if (busy) return;
        error = '';
        if (password !== confirm) { error = 'The passwords do not match.'; return; }
        busy = true;
        try {
            replacement = await CampusFixAPI.recoverPassword(email.trim(), code, password);
            code = ''; password = ''; confirm = '';
        } catch (cause) { error = cause instanceof Error ? cause.message : 'Unable to reset your password. Try again.'; }
        finally { busy = false; }
    }
</script>
<svelte:head><title>Reset password | CampusFix</title><meta name="referrer" content="no-referrer" /></svelte:head>
<main class="recovery-page"><div class="recovery-panel">
    <a href={resolve('/')}>CampusFix</a>
    {#if replacement}
        <h1>Your password has been reset</h1>
        <p>Save this replacement recovery code before signing in with your new password.</p>
        <RecoveryCode code={replacement} oncontinue={() => goto(resolve('/login'), { invalidateAll: true })} />
    {:else}
        <h1>Reset your password</h1>
        <p>Enter the email on your account and the recovery code you saved.</p>
        {#if error}<p role="alert" class="notice-box">{error}</p>{/if}
        <form onsubmit={submit} aria-busy={busy}>
            <label for="recovery-email">Email address</label><input id="recovery-email" type="email" autocomplete="email" required bind:value={email} />
            <label for="recovery-code">Recovery code</label><input id="recovery-code" autocomplete="off" spellcheck="false" required maxlength="120" bind:value={code} />
            <label for="new-password">New password</label><input id="new-password" type="password" autocomplete="new-password" required bind:value={password} />
            <small>Use at least 6 characters, including an uppercase letter, a lowercase letter, a number, and a symbol.</small>
            <label for="confirm-new-password">Confirm new password</label><input id="confirm-new-password" type="password" autocomplete="new-password" required bind:value={confirm} />
            <button class="btn-primary" disabled={busy}>{busy ? 'Resetting…' : 'Reset password'}</button>
        </form>
        <p>If you lost your code, contact your CampusFix administrator for help verifying your identity.</p>
        <a href={resolve('/login')}>Back to login</a>
    {/if}
</div></main>
<style>
    .recovery-page { min-height: 80vh; padding: 36px 20px; display: grid; place-items: center; background: #f2f6f1; }
    .recovery-panel { width: 100%; max-width: 620px; background: white; padding: clamp(24px, 5vw, 44px); border: 1px solid #d7dfd7; border-radius: 18px; }
    h1 { color: #004d46; margin: 24px 0 12px; }
    p { line-height: 1.6; }
    form { display: grid; gap: 12px; }
    input { width: 100%; box-sizing: border-box; padding: 13px; border: 1px solid #b8c8bf; border-radius: 8px; }
    small { margin-bottom: 8px; }
    a { color: #005b4b; }
</style>