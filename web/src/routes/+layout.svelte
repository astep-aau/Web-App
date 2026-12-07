<script lang="ts">
	import '../app.css';
	import { afterNavigate } from '$app/navigation';
	import { resolve } from '$app/paths';
	import { page } from '$app/state';
	import { groups, groupKey } from '$lib/groups.js';

	let { children } = $props();

	/** Only used on narrow screens, where the sidebar becomes a drop-down menu. */
	let menuOpen = $state(false);
	afterNavigate(() => (menuOpen = false));

	const isActive = (href: string) =>
		page.url.pathname === href || page.url.pathname.startsWith(href + '/');
</script>

<svelte:head>
	<title>aSTEP Project</title>
</svelte:head>

<svelte:window onkeydown={(e) => e.key === 'Escape' && (menuOpen = false)} />

<a class="skip-link" href="#content">Skip to content</a>

<div class="shell">
	<aside class:open={menuOpen}>
		<div class="top">
			<a class="brand" href={resolve('/')} aria-label="aSTEP Project home">aSTEP</a>
			<button
				class="menu-button"
				aria-expanded={menuOpen}
				aria-controls="sidebar-nav"
				onclick={() => (menuOpen = !menuOpen)}
			>
				{menuOpen ? 'Close' : 'Menu'}
			</button>
		</div>

		<nav id="sidebar-nav" aria-label="Projects">
			<p class="label">Projects</p>
			<ul>
				{#each groups as group (groupKey(group))}
					<li>
						{#if group.kind === 'internal'}
							{@const href = resolve(group.path)}
							{@const active = isActive(href)}
							<a {href} class:active aria-current={active ? 'page' : undefined}>{group.name}</a>
						{:else}
							<!-- Redirects to the group's own site: a full page load, not client-side routing. -->
							<a href={resolve('/[slug]', { slug: group.slug })} data-sveltekit-reload>
								{group.name}
								<span class="external" aria-label="(opens the group's own site)">↗</span>
							</a>
						{/if}
					</li>
				{/each}
			</ul>
		</nav>
	</aside>

	<main id="content">
		{@render children()}
	</main>
</div>

<style>
	.skip-link {
		position: absolute;
		left: 8px;
		top: -48px;
		z-index: 100;
		padding: 8px 12px;
		border-radius: var(--radius-sm);
		background: var(--color-primary);
		color: var(--color-on-primary);
		text-decoration: none;
	}

	.skip-link:focus {
		top: 8px;
	}

	.shell {
		display: grid;
		grid-template-columns: var(--sidebar-width) minmax(0, 1fr);
		min-height: 100vh;
	}

	aside {
		position: sticky;
		top: 0;
		height: 100vh;
		overflow-y: auto;
		padding: 20px 12px;
		border-right: 1px solid var(--color-border);
		background: var(--color-surface);
	}

	.top {
		display: flex;
		align-items: center;
		justify-content: space-between;
		padding: 0 10px;
	}

	.brand {
		color: var(--color-text);
		font-family: var(--font-mono);
		font-size: 1.125rem;
		font-weight: 600;
		letter-spacing: -0.02em;
		text-decoration: none;
	}

	.menu-button {
		display: none;
		padding: 6px 12px;
		border: 1px solid var(--color-border);
		border-radius: var(--radius-sm);
		background: var(--color-surface);
		font-size: 0.875rem;
		font-weight: 500;
		cursor: pointer;
	}

	.label {
		margin: 28px 10px 8px;
		color: var(--color-text-muted);
		font-size: 0.75rem;
		font-weight: 600;
		letter-spacing: 0.06em;
		text-transform: uppercase;
	}

	ul {
		display: flex;
		flex-direction: column;
		gap: 2px;
		margin: 0;
		padding: 0;
		list-style: none;
	}

	nav a {
		display: flex;
		align-items: center;
		justify-content: space-between;
		gap: 8px;
		padding: 8px 10px;
		border-radius: var(--radius-sm);
		color: var(--color-text-muted);
		font-size: 0.9375rem;
		font-weight: 500;
		text-decoration: none;
		transition:
			background var(--duration) ease,
			color var(--duration) ease;
	}

	nav a:hover {
		background: var(--color-surface-muted);
		color: var(--color-text);
	}

	nav a.active {
		background: var(--color-primary-soft);
		color: var(--color-primary);
	}

	.external {
		color: var(--color-text-muted);
		font-size: 0.8125rem;
	}

	main {
		width: 100%;
		max-width: 1680px;
		margin: 0 auto;
		padding: 24px var(--page-gutter) 32px;
	}

	/* Narrow screens: the sidebar becomes a top bar, and the project list a drop-down menu. */
	@media (max-width: 800px) {
		.shell {
			grid-template-columns: minmax(0, 1fr);
		}

		aside {
			z-index: 50;
			height: auto;
			overflow: visible;
			padding: 0;
			border-right: none;
			border-bottom: 1px solid var(--color-border);
		}

		.top {
			height: var(--header-height);
			padding: 0 var(--page-gutter);
		}

		.menu-button {
			display: block;
		}

		nav {
			display: none;
			position: absolute;
			left: 0;
			right: 0;
			top: 100%;
			max-height: calc(100vh - var(--header-height));
			overflow-y: auto;
			padding: 4px 12px 16px;
			border-bottom: 1px solid var(--color-border);
			background: var(--color-surface);
			box-shadow: var(--shadow-md);
		}

		aside.open nav {
			display: block;
		}

		.label {
			margin-top: 12px;
		}
	}
</style>
