import type { Pathname } from '$app/types';

type GroupBase = {
	/** Name shown on the hub card and in the header. */
	name: string;
	/** One-liner shown on the hub card. */
	description: string;
	/** Optional: team or group number shown on the card. */
	team?: string;
};

/** A page built inside this repo, under src/routes/<folder>. */
export type InternalGroup = GroupBase & {
	kind: 'internal';
	/** Route of the page; must match a folder in src/routes (type-checked). */
	path: Pathname;
};

/** A group that hosts its own frontend on the server; the hub just links to it. */
export type ExternalGroup = GroupBase & {
	kind: 'external';
	/**
	 * Short name in the hub's own URL: /webapp/<slug> redirects to `url`, so that link keeps
	 * working if the group moves its site. Lowercase letters, digits and dashes.
	 */
	slug: string;
	/**
	 * Where the group's site lives. Use a path on our own server (e.g. '/map-matching/') when
	 * the group is behind the shared ingress, or a full https:// URL if it runs elsewhere.
	 */
	url: string;
};

export type Group = InternalGroup | ExternalGroup;

/**
 * One entry per group. The hub (front page) and the header are built from this list.
 *
 * Your group has its own repo deployed on the server? (see templates/group-repo/README.md)
 *   Add { kind: 'external', slug, name, description, url: '/<your-path>/' }.
 *
 * Your group builds its page inside this repo?
 *   1. Create src/routes/<your-group>/+page.svelte
 *   2. Add { kind: 'internal', name, description, path: '/<your-group>' }.
 */
export const groups: Group[] = [
	{
		kind: 'internal',
		path: '/road-network',
		name: 'Road Network',
		description: 'Beijing road network (OSM edges) rendered on a Leaflet map.'
	},
	{
		kind: 'internal',
		path: '/attribute-prediction',
		name: 'Attribute Prediction',
		description: 'Predicted road attributes compared with the real ones, per segment and per class.'
	},
	{
		kind: 'external',
		slug: 'similar-trajectories',
		url: '/similar-trajectories/',
		name: 'Similar Trajectory Retrieval',
		team: 'Group 12',
		description: "Compare a model's top-k similar trajectories with the ground truth on a map."
	},
	{
		kind: 'external',
		slug: 'travel-time-prediction-gr10',
		url: '/travel-time-prediction-gr10/',
		name: 'Travel Time Prediction',
		team: 'Group 10',
		description:
			'Predicts how long a car trip between two places in Beijing takes, and draws the fastest route on a map.'
	}
	// Example of a group with its own frontend on the server:
	// {
	// 	kind: 'external',
	// 	slug: 'map-matching',
	// 	url: '/map-matching/',
	// 	name: 'Map Matching',
	// 	team: 'Group 3',
	// 	description: 'GPS trajectories matched to the road network with FMM and STMATCH.'
	// }
];

/** Stable key for a group (used in {#each} blocks). */
export const groupKey = (group: Group) => (group.kind === 'internal' ? group.path : group.slug);

/** The external group with this slug, if any. */
export const externalGroup = (slug: string) =>
	groups.find((g): g is ExternalGroup => g.kind === 'external' && g.slug === slug);
