<script lang="ts">
	import { resolve } from '$app/paths';
	import { groups, groupKey, type Group } from '$lib/groups.js';

	// External groups go through /webapp/<slug>, which redirects to their own site.
	const hrefOf = (group: Group) =>
		group.kind === 'internal' ? resolve(group.path) : resolve('/[slug]', { slug: group.slug });
</script>

<svelte:head>
	<title>aSTEP Project</title>
</svelte:head>

<section class="intro">
	<h1>aSTEP Project</h1>
	<p>Every group's solution in one place. Pick a project to open it.</p>
</section>

{#if groups.length === 0}
	<p class="empty">No projects yet. Add one in <code>src/lib/groups.ts</code>.</p>
{:else}
	<ul class="grid">
		{#each groups as group (groupKey(group))}
			<li>
				<a
					class="card"
					href={hrefOf(group)}
					data-sveltekit-reload={group.kind === 'external' ? true : undefined}
				>
					<div class="top">
						<h2>{group.name}</h2>
						{#if group.team}<span class="team">{group.team}</span>{/if}
					</div>
					<p>{group.description}</p>
					<span class="open" aria-hidden="true">Open project →</span>
				</a>
			</li>
		{/each}
	</ul>
{/if}

<style>
	.intro {
		margin: 16px 0 28px;
	}

	h1 {
		margin: 0 0 6px;
		font-family: var(--font-mono);
		font-size: 1.75rem;
		font-weight: 600;
		letter-spacing: -0.02em;
	}

	.intro p,
	.empty {
		margin: 0;
		color: var(--color-text-muted);
	}

	.grid {
		display: grid;
		grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
		gap: 16px;
		margin: 0;
		padding: 0;
		list-style: none;
	}

	.card {
		display: flex;
		flex-direction: column;
		gap: 8px;
		height: 100%;
		padding: 20px;
		border: 1px solid var(--color-border);
		border-radius: var(--radius-lg);
		background: var(--color-surface);
		box-shadow: var(--shadow-sm);
		color: var(--color-text);
		text-decoration: none;
		transition:
			border-color var(--duration) ease,
			box-shadow var(--duration) ease,
			transform var(--duration) ease;
	}

	.card:hover {
		border-color: var(--color-primary);
		box-shadow: var(--shadow-md);
		transform: translateY(-2px);
	}

	.top {
		display: flex;
		align-items: baseline;
		justify-content: space-between;
		gap: 12px;
	}

	h2 {
		margin: 0;
		font-size: 1.125rem;
	}

	.team {
		flex-shrink: 0;
		padding: 2px 8px;
		border-radius: 999px;
		background: var(--color-primary-soft);
		color: var(--color-primary);
		font-size: 0.75rem;
		font-weight: 600;
	}

	.card p {
		flex: 1;
		margin: 0;
		color: var(--color-text-muted);
		font-size: 0.9375rem;
	}

	.open {
		color: var(--color-primary);
		font-size: 0.875rem;
		font-weight: 600;
	}
</style>
