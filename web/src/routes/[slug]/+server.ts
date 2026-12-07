import { error, redirect } from '@sveltejs/kit';
import { externalGroup } from '$lib/groups.js';
import type { RequestHandler } from './$types.js';

/**
 * /webapp/<slug> sends the visitor on to that group's own frontend (see `url` in groups.ts).
 * Pages built in this repo (src/routes/<folder>) are matched first, so they are never caught here.
 */
export const GET: RequestHandler = ({ params }) => {
	const group = externalGroup(params.slug);
	if (!group) error(404, `No project called "${params.slug}"`);
	// 307: temporary, so browsers don't cache it and a changed url takes effect at once.
	redirect(307, group.url);
};
