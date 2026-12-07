# aSTEP Web-App: hubben for alle gruppers projekter

Web-App er forsiden for aSTEP-projekterne:

**https://cs-astep02.srv.aau.dk/webapp**

Hver gruppe har sit eget repo og sin egen frontend. Hubben samler dem: der er et kort og et menupunkt
i sidebaren for hver gruppe, og et klik sender en videre til gruppens egen side.

```
cs-astep02.srv.aau.dk/webapp                      hubben (dette repo)
cs-astep02.srv.aau.dk/webapp/<gruppe>        ->   redirect til gruppens side
cs-astep02.srv.aau.dk/<gruppe>/                   gruppens egen frontend (gruppens repo)
```

Hubben viser ikke selv gruppernes sider, den linker kun. Er en gruppes app nede, lander man på en
fejlside.

---

## Få jeres gruppe med i hubben

Kort fortalt deployer I jeres app til serveren fra jeres eget repo og tilføjer så én linje her.

### 1. Læg jeres repo i astep-aau

Serverens deploy-runner kører kun jobs for repos i organisationen **astep-aau**. Ligger jeres repo et
andet sted, fx som en fork på en personlig konto, så opret et tomt repo i astep-aau og push jeres kode
derind:

```bash
git remote add astep https://github.com/astep-aau/<jeres-repo>.git
git push astep main
```

I kan godt beholde jeres fork og arbejde videre i den. Push så også til `astep`, når I vil deploye.

### 2. Tilføj deploy-filerne

Kopiér skabelonen fra [`templates/group-repo/`](templates/group-repo/) ind i jeres repo, og følg
[README'en der](templates/group-repo/README.md). Det drejer sig om:

| Fil | Hvad den gør |
| --- | --- |
| `.github/workflows/deploy.yml` | Bygger jeres Docker-image og deployer det ved hvert push til `main` |
| `k8s/app.yaml` | Kører appen på serveren under `cs-astep02.srv.aau.dk/<jeres-navn>` |
| `Dockerfile` (skriver I selv) | Starter jeres webserver på port 3000 |

Erstat `my-group` med jeres navn (små bogstaver og bindestreger) i begge skabelonfiler.

### 3. Få appen til at virke under jeres sti

Serveren sender `/<jeres-navn>/...` uændret videre til jeres app, så appen skal selv bruge stien til
links, CSS, JS og API-kald. Stien står i miljøvariablen `BASE_PATH`. Ellers går forespørgslerne til
forsiden på `/` eller til Web-App's API på `/api`.

Ofte er det nok at gøre to ting:

- Brug **relative stier** i frontenden, altså `api/search` og ikke `/api/search`, og `style.css` og
  ikke `/style.css`.
- Montér serveren under `BASE_PATH`, og redirect `/<jeres-navn>` til `/<jeres-navn>/`.

Se [README'en i skabelonen](templates/group-repo/README.md#3-kør-under-jeres-sti-base-path) for de
mest brugte frameworks. Repoet
[Similar-trajectory-retrieval-top-k](https://github.com/astep-aau/Similar-trajectory-retrieval-top-k)
er et eksempel på en Express-app, der er sat op på den måde (`web/server.js`).

Test det lokalt, før I pusher:

```powershell
$env:BASE_PATH = "/<jeres-navn>"; $env:PORT = "3001"; npm start   # eller tilsvarende
# åbn http://localhost:3001/<jeres-navn>/
```

### 4. Deploy

Merge til `main` i astep-repoet. Workflowet bygger image'et og deployer det. Følg med under
*Actions* på GitHub.

**Første gang:** gør jeres pakke public under *astep-aau → Packages → \<jeres-navn\> → Package
settings → Change visibility*. Serveren har ingen login til ghcr.io, så private images kan den ikke
hente, og podden ender i `ImagePullBackOff`.

### 5. Kom med i hubben

Lav en PR i dette repo, hvor I tilføjer jeres gruppe i [`web/src/lib/groups.ts`](web/src/lib/groups.ts):

```ts
{
	kind: 'external',
	slug: 'jeres-navn',     // hub-linket bliver /webapp/jeres-navn
	url: '/jeres-navn/',    // hvor jeres app ligger på serveren
	name: 'Jeres projekt',
	team: 'Group 12',
	description: 'Én sætning om hvad projektet gør.'
}
```

Når PR'en er merget, dukker I op i sidebaren og på forsiden.

---

## Databasen

Alle grupper bruger den samme Postgres-database (`dataset-postgres` i namespace `main`). Hver gruppe
har sit **eget schema**, fx `map_matching` eller `attribute_prediction`. Fælles data som `osm_edges`
ligger i `public`.

- Skabelonen giver jeres app forbindelsen som miljøvariabler (`POSTGRES_HOST`, `POSTGRES_DB`,
  `POSTGRES_USER` og så videre). Læser jeres kode andre navne, fx `PGHOST`, så ret navnene i
  `k8s/app.yaml`.
- Rør kun jeres eget schema. Alle bruger den samme database-bruger, og den må alt, så databasen
  stopper jer ikke, hvis I rammer forkert.

---

## Hvis noget går galt

| Problem | Årsag og løsning |
| --- | --- |
| Deploy-jobbet står i kø ("Waiting for a runner") | Runneren på serveren kører ikke. Se [Runneren](#runneren) nedenfor. |
| Podden står i `ImagePullBackOff` | Pakken på ghcr.io er privat. Gør den public (trin 4). |
| Siden loader uden CSS/JS, eller viser forsidens 404 | Appen bruger ikke sin base path (trin 3). |
| `/webapp/<gruppe>` giver 404 | Gruppen er ikke tilføjet i `groups.ts`, eller `slug` er stavet forkert. |
| Logs | `kubectl logs deployment/<jeres-navn> -n main` på serveren |

Prøv ikke subdomæner som `<gruppe>.cs-astep02.srv.aau.dk`. De findes ikke i DNS og virker kun for den,
der har skrevet dem i sin egen `hosts`-fil.

### Runneren

Deploy fra alle repos i astep-aau kører gennem én self-hosted runner på serveren, servicen
`actions.runner.astep-aau.cs-astep02`. Er den nede, står alle deploy-jobs i kø. GitHub holder dem i
op til 24 timer og kører dem, så snart runneren er oppe igen.

Servicen kører som en AAU-bruger. Angives brugeren med navn, kan den ikke startes under opstart af
serveren, fordi AAU-konti ikke kan slås op endnu på det tidspunkt. Så fejler den med `217/USER`.
Rettelsen er at angive brugeren med UID. Det kræver sudo:

```bash
sudo mkdir -p /etc/systemd/system/actions.runner.astep-aau.cs-astep02.service.d
printf '[Service]\nUser=252461\n' | sudo tee /etc/systemd/system/actions.runner.astep-aau.cs-astep02.service.d/override.conf
sudo systemctl daemon-reload
sudo systemctl restart actions.runner.astep-aau.cs-astep02
systemctl status actions.runner.astep-aau.cs-astep02 --no-pager
```

Start ikke den gamle `actions.runner.astep-aau-webapp`-service. Den bruger samme mappe.

---

## Udvikling af hubben

```bash
cd web
npm install
npm run dev        # http://localhost:5173/webapp
npm run check      # typetjek, kører også i CI
```

`npm run dev` sender `/api` videre til API'et på `localhost:8080`. Start det med `dotnet run` i `api/`
eller `docker compose up api`. Det skal kun bruges til siderne, der er bygget i dette repo, fx Road
Network.

| Mappe | Indhold |
| --- | --- |
| `web/` | Hubben (SvelteKit). Gruppelisten ligger i `web/src/lib/groups.ts`. |
| `api/` | Fælles API (ASP.NET) for de sider, der ligger i dette repo |
| `k8s/` | Kubernetes-filer for hubben og API'et |
| `templates/group-repo/` | Skabelonen, som grupperne kopierer ind i deres eget repo |

For at teste en gruppes redirect lokalt tilføjer I en midlertidig linje i `groups.ts` med en fuld URL,
fx `url: 'http://localhost:3001/jeres-navn/'`. Husk at fjerne den igen, før I committer.

Push til `main` bygger og deployer både hubben og API'et (`.github/workflows/deploy.yml`).
