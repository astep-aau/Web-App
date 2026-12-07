# web: aSTEP-hubben (SvelteKit)

Se [README'en i roden af repoet](../README.md) for hvordan grupper kommer med i hubben.

```bash
npm install
npm run dev     # http://localhost:5173/webapp
npm run check   # typetjek
npm run build   # produktionsbuild (adapter-node), bruges af Dockerfile
```

- Gruppelisten: `src/lib/groups.ts`
- Sidebar og layout: `src/routes/+layout.svelte`
- Forsiden med kortene: `src/routes/+page.svelte`
- Redirect `/webapp/<slug>` til gruppens side: `src/routes/[slug]/+server.ts`
