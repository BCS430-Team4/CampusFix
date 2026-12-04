<script lang="ts">
    let { code, oncontinue }: { code: string; oncontinue: () => void } = $props();
    let saved = $state(false);
    let message = $state('');
    async function copy() {
        try { await navigator.clipboard.writeText(code); message = 'Recovery code copied.'; }
        catch { message = 'Select the code below and copy it manually.'; }
    }
    function download() {
        const url = URL.createObjectURL(new Blob([
            'CampusFix password recovery code\n\n' + code +
            '\n\nKeep this code in a safe place. Anyone with it can reset your password. It works once.\n'
        ], { type: 'text/plain' }));
        const link = document.createElement('a');
        link.href = url; link.download = 'CampusFix-recovery-code.txt'; link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        message = 'Recovery code download started.';
    }
</script>

<section aria-labelledby="save-recovery-title">
    <h2 id="save-recovery-title">Save your recovery code</h2>
    <p>You can use this code once if you forget your password. Save it in a password manager or print it and keep it somewhere safe.</p>
    <p>Anyone with this code can reset your password. You will see it only on this screen. A new code replaces any older one.</p>
    <code>{code}</code>
    <div class="actions">
        <button class="btn-secondary" type="button" onclick={copy}>Copy code</button>
        <button class="btn-secondary" type="button" onclick={download}>Download code</button>
    </div>
    <p role="status">{message}</p>
    <label><input type="checkbox" bind:checked={saved} /> I saved my recovery code somewhere safe.</label>
    <button class="btn-primary" type="button" disabled={!saved} onclick={oncontinue}>Continue</button>
</section>

<style>
    section { max-width: 600px; }
    h2 { color: var(--brand, #004d46); }
    p { line-height: 1.6; }
    code { display: block; padding: 20px; border: 1px solid #a7c9bb; background: #eff7f1; color: #153c32; border-radius: 10px; overflow-wrap: anywhere; font-size: 18px; user-select: all; }
    .actions { display: flex; flex-wrap: wrap; gap: 12px; margin-top: 18px; }
    label { display: flex; align-items: center; gap: 12px; margin: 24px 0; }
    input { width: 20px; height: 20px; }
</style>
