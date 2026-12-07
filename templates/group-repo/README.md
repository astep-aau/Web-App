# Få jeres gruppes app på aSTEP-serveren

Hver gruppe har sit eget repo og deployer selv. Hubben på `https://cs-astep02.srv.aau.dk/webapp`
linker bare videre til jeres side. Alle bruger den samme Postgres-database, hver gruppe i sit eget schema.

Når I er færdige, ligger jeres app på `https://cs-astep02.srv.aau.dk/<jeres-navn>` og bliver
deployet igen ved hvert push til `main`.

**Kort tjekliste**

- [ ] `deploy.yml` og `k8s/app.yaml` er kopieret ind, og `my-group` er erstattet med jeres navn
- [ ] Der ligger en `Dockerfile` i roden, og appen lytter på port 3000
- [ ] Appen kører under `/<jeres-navn>` (base path), også CSS, JS og API-kald
- [ ] Image'et på ghcr.io er public
- [ ] I har lavet en PR med jeres gruppe i `groups.ts` i Web-App

**Brug en sti, ikke et subdomæne.** Subdomæner som `<gruppe>.cs-astep02.srv.aau.dk` findes ikke i
DNS, så de virker kun for den, der har skrevet dem i sin egen `hosts`-fil. Brug
`cs-astep02.srv.aau.dk/<jeres-navn>`, som skabelonen gør.

## 1. Kopiér skabelonen ind i jeres repo

Kopiér disse to filer ind i roden af jeres repo, med samme stier:

```
.github/workflows/deploy.yml
k8s/app.yaml
```

Erstat alle forekomster af `my-group` i begge filer med jeres navn: små bogstaver og bindestreger,
fx `map-matching`. Navnet bliver både URL-stien, navnet på deployment'en og navnet på Docker-image'et.
Det skal være unikt blandt grupperne.

## 2. Tilføj en Dockerfile i roden af repoet

Workflowet bygger `Dockerfile` i roden af repoet. Den skal starte en webserver, der lytter på
port 3000. Hvis I bruger en anden port, så ret `containerPort` og `PORT` i `k8s/app.yaml`.

Eksempel for en Node-app (fx SvelteKit med `adapter-node`):

```dockerfile
FROM node:22-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM node:22-alpine
WORKDIR /app
COPY --from=build /app/build ./build
COPY --from=build /app/package*.json ./
RUN npm ci --omit=dev
ENV PORT=3000
EXPOSE 3000
CMD ["node", "build"]
```

Har I en backend og en frontend i hver sin container, så kopiér Deployment- og Service-blokkene i
`k8s/app.yaml` én gang til (fx `my-group-api`). Tilføj også en ekstra sti i Ingress'en, fx `/my-group/api`.

## 3. Kør under jeres sti (base path)

Serveren sender `/my-group/...` uændret videre til jeres app. Jeres app skal derfor selv bruge
`/my-group` foran alle links, CSS, JS og API-kald. Stien står i miljøvariablen `BASE_PATH`.

Glemmer I det, går en forespørgsel som `/assets/app.js` eller `/_next/...` til den gamle
aSTEP-forside, som ligger på `/` og fanger alle stier, ingen andre har taget. Siden loader så uden
styling eller viser forsidens 404. Det gælder især Next.js, som forsiden også er bygget med.

| Framework | Indstilling |
| --- | --- |
| SvelteKit | `kit.paths.base = '/my-group'` |
| Vite (React/Vue) | `base: '/my-group/'` i `vite.config` |
| Next.js | `basePath: '/my-group'` i `next.config` |
| Angular | `ng build --base-href /my-group/` |
| ASP.NET | `app.UsePathBase("/my-group")` |
| FastAPI / Flask | mount appen under `/my-group`, eller sæt `root_path` |

## 4. Databasen

Forbindelsesoplysningerne kommer ind som miljøvariabler i containeren:

```
POSTGRES_HOST  POSTGRES_PORT  POSTGRES_DB  POSTGRES_USER  POSTGRES_PASSWORD
```

Brug **kun jeres eget schema** (fx `map_matching.*`) og læs fra fælles tabeller som `osm_edges`.
Ret ikke i andre gruppers schemas eller i de fælles tabeller. Alle grupper bruger lige nu den samme
database-bruger, og den må alt, så databasen stopper jer ikke, hvis I rammer forkert.

Opret jeres schema med et navn efter projektet, fx `similar_trajectories`, og sæt det i jeres
forbindelse (`SET search_path TO similar_trajectories, public`).

Skabelonen deployer til namespace `main`, fordi `postgres-secret` kun findes der. Secrets kan ikke
deles mellem namespaces, så vil I bruge jeres eget namespace, skal secret'en kopieres derind først.

Lokalt kan I køre mod den lokale Postgres fra data-repoet med de samme variabler.

## 5. Kom med i hubben

Lav en PR til [astep-aau/Web-App](https://github.com/astep-aau/Web-App), hvor I tilføjer jeres gruppe i
`web/src/lib/groups.ts`:

```ts
{
	kind: 'external',
	slug: 'my-group', // hub-linket bliver /webapp/my-group, som redirecter til url
	url: '/my-group/',
	name: 'Map Matching',
	team: 'Group 3',
	description: 'GPS trajectories matched to the road network with FMM and STMATCH.'
}
```

## Hvis noget går galt

- **Deploy-jobbet starter aldrig ("Waiting for a runner").** Organisationens runner
  (`actions.runner.astep-aau.cs-astep02` på serveren) er nede. Den, der administrerer serveren,
  kan tjekke den med `systemctl status actions.runner.astep-aau.cs-astep02`.
- **Podden hænger i `ImagePullBackOff`.** Image'et på ghcr.io er privat. Gør pakken public under
  *Package settings → Change visibility*, eller få lagt en pull secret i klyngen.
- **Siden loader uden CSS/JS.** Base path mangler. Se trin 3.
- **Logs:** `kubectl logs deployment/my-group -n main`
