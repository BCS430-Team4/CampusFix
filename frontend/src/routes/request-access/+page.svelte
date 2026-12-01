<script lang="ts">
  import { resolve } from '$app/paths';
</script>

<svelte:head>
  <title>Request Staff Access | CampusFix</title>
</svelte:head>

<main class="app auth-page">
  <section class="auth-card" aria-labelledby="request-title">
    <a class="brand auth-brand" href={resolve('/')}>CampusFix</a>

    <h1 id="request-title" class="headline">Request staff access</h1>
    <p class="secondary-text">Create a student account, then ask your CampusFix administrator to grant technician or admin access to that email address.</p>

    <p class="auth-switch">
      <a href={resolve('/signup')}>Back to signup</a>
      ·
      <a href={resolve('/login')}>Log in</a>
    </p>
  </section>
</main>

<style>
  .auth-page {
    min-height: 100vh;
    display: grid;
    place-items: center;
    padding: 24px;
    background: var(--bg-alt);
  }

  .auth-card {
    width: min(100%, 420px);
    padding: 28px;
    border: 1px solid var(--border);
    border-radius: var(--radius);
    background: var(--bg);
  }

  .auth-brand {
    color: var(--green);
    margin-bottom: 18px;
  }

  h1 {
    margin: 0;
    font-size: 28px;
  }

  .auth-card > p {
    margin: 6px 0 22px;
    font-size: 14px;
  }

  .auth-switch {
    margin: 20px 0 0;
    text-align: center;
    font-size: 13px;
  }

  .auth-switch a {
    color: var(--green-accent);
    font-weight: 600;
  }
</style>
