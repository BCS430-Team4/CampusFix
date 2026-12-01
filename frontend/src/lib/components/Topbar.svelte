<script lang="ts">
  import { page } from '$app/state';
  import { resolve } from '$app/paths';
  let { title = '', idLabel = '', backHref = '/student' }: { title?: string; idLabel?: string; backHref?: '/student' | '/my-tickets' | '/map' } = $props();
</script>

<header class="topbar">
  {#if title}
    <a class="back-row" href={resolve(backHref)}>
      <span aria-hidden="true">←</span>
      <div>
        {#if idLabel}<div class="topbar-id">{idLabel}</div>{/if}
        <div class="title headline">{title}</div>
      </div>
    </a>
  {:else}
    <div class="row">
      <a class="brand headline" href={resolve('/student')}>CampusFix</a>
      <div class="topbar-right"><span class="pill-role">{page.data.role}</span><a class="avatar" href={resolve('/profile')} aria-label="Open profile">{page.data.initials}</a></div>
    </div>
  {/if}
</header>

