<script lang="ts">
  import { onMount } from "svelte";
  import "leaflet/dist/leaflet.css";
  import type { FeatureGroup, Map as LeafletMap } from "leaflet";
  import type { Geometry, MultiPoint } from "geojson";

  // One row per dataset and algorithm, e.g. { source: "beijing", dataset: "traj_valid", algorithm: "stmatch", trips: 620169 }
  type Dataset = { source: string; dataset: string; algorithm: string; trips: number };

  type Trip = {
    trajectoryId: string;
    status: string;
    originId: number | null;
    destinationId: number | null;
    roadPoints: number[] | null;
    gpsPoints: number | null;
  };

  type Route = {
    gps: MultiPoint | null;
    trueRoute: Geometry | null;
    matchedRoute: Geometry | null;
    trueRoadPoints: number[] | null;
  };

  const PAGE_SIZE = 100;
  const COLORS = { truth: "#16a34a", matched: "#dc2626", gps: "#1d4ed8" };
  const CITIES: Record<string, { name: string; center: [number, number] }> = {
    beijing: { name: "Beijing", center: [39.9042, 116.4074] },
    porto: { name: "Porto", center: [41.1579, -8.6291] }
  };

  let datasets = $state<Dataset[]>([]);
  let city = $state("beijing");
  let dataset = $state("");
  let algorithm = $state("stmatch");
  let page = $state(0);
  let trips = $state<Trip[]>([]);
  let selected = $state<Trip>();
  let selectedNumber = $state(0);
  // How many of the true road segments the matched route also has
  let found = $state(0);
  let trueCount = $state(0);
  let error = $state<string>();

  // The datasets in the chosen city that have results, e.g. ["traj_valid", "traj_test"]
  const datasetNames = $derived([...new Set(datasets.filter((d) => d.source === city).map((d) => d.dataset))]);
  const algorithms = $derived(datasets.filter((d) => d.dataset === dataset).map((d) => d.algorithm));
  const total = $derived(datasets.find((d) => d.dataset === dataset && d.algorithm === algorithm)?.trips ?? 0);
  const pageCount = $derived(Math.max(Math.ceil(total / PAGE_SIZE), 1));

  let mapElement!: HTMLDivElement;
  let listElement!: HTMLDivElement;
  let leaflet!: typeof import("leaflet");
  let map!: LeafletMap;
  let layers!: FeatureGroup;

  onMount(async () => {
    leaflet = await import("leaflet");
    map = leaflet.map(mapElement);
    leaflet.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
      attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    }).addTo(map);
    layers = leaflet.featureGroup().addTo(map);

    datasets = (await get("/datasets")) ?? [];
    await changeCity("beijing");
  });

  // Fetches from our API. Returns null and shows an error if it fails
  async function get(path: string) {
    try {
      const response = await fetch(`${import.meta.env.VITE_API_URL ?? ""}/api/map-matching${path}`);
      if (response.ok) {
        error = undefined;
        return await response.json();
      }
      error = `API error ${response.status} for ${path}`;
    } catch {
      error = "Could not reach the API";
    }
    return null;
  }

  async function loadTrips() {
    trips = (await get(`/trips?dataset=${dataset}&algorithm=${algorithm}&page=${page}`)) ?? [];
    listElement.scrollTop = 0;
  }

  async function changeCity(name: string) {
    city = name;
    map.setView(CITIES[name].center, 12);
    // Start with the validation dataset if there is one
    await changeDataset(datasetNames.find((n) => n.endsWith("valid")) ?? datasetNames[0] ?? "");
  }

  async function changeDataset(name: string) {
    dataset = name;
    if (!algorithms.includes(algorithm)) algorithm = algorithms[0] ?? "stmatch";
    page = 0;
    clearMap();

    if (!dataset) {
      trips = [];
      return;
    }
    await loadTrips();
  }

  async function changeAlgorithm(name: string) {
    algorithm = name;
    page = 0;
    clearMap();
    await loadTrips();
  }

  // Pages are shown as 1, 2, 3, ... but page starts at 0 in the code
  async function goToPage(number: number) {
    if (Number.isNaN(number)) return;
    page = Math.min(Math.max(Math.round(number), 1), pageCount) - 1;
    await loadTrips();
  }

  function clearMap() {
    selected = undefined;
    layers.clearLayers();
  }

  async function showTrip(trip: Trip, number: number) {
    selected = trip;
    selectedNumber = number;
    const route: Route | null = await get(`/trips/${encodeURIComponent(trip.trajectoryId)}?dataset=${dataset}&algorithm=${algorithm}`);
    if (!route) return;

    const trueRoads = new Set(route.trueRoadPoints ?? []);
    const matchedRoads = new Set(trip.roadPoints ?? []);
    trueCount = trueRoads.size;
    found = [...trueRoads].filter((road) => matchedRoads.has(road)).length;

    // Drawn from the bottom up: true route, matched route, then the GPS points on top
    layers.clearLayers();
    if (route.trueRoute) {
      leaflet.geoJSON(route.trueRoute, { style: { color: COLORS.truth, weight: 10, opacity: 0.8 } }).addTo(layers);
    }
    if (route.matchedRoute) {
      leaflet.geoJSON(route.matchedRoute, { style: { color: COLORS.matched, weight: 4 } }).addTo(layers);
    }
    if (route.gps) {
      const points = route.gps.coordinates.map(([lon, lat]) => leaflet.latLng(lat, lon));
      // With many GPS points (Porto), a dashed line shows the order they were recorded in
      if (points.length > 2) {
        leaflet.polyline(points, { color: COLORS.gps, weight: 2, dashArray: "4 6" }).addTo(layers);
      }
      // Small dots when there are many points (Porto), big dots when there are only a start and an end (Beijing)
      const radius = points.length > 2 ? 3 : 6;
      for (const point of points) {
        leaflet.circleMarker(point, { radius, color: COLORS.gps, weight: 2, fillColor: "white", fillOpacity: 1 }).addTo(layers);
      }
    }

    map.fitBounds(layers.getBounds(), { padding: [40, 40] });
  }
</script>

<svelte:head>
  <title>Map Matching · aSTEP</title>
</svelte:head>

<header class="page-header">
  <h1>Map Matching</h1>
  <p>GPS trips matched to the road network. Pick a trip to compare the matched route with the true route.</p>
</header>

{#if error}
  <p class="error">{error}</p>
{/if}

<div class="controls">
  <label>
    City
    <select value={city} onchange={(event) => changeCity(event.currentTarget.value)}>
      {#each Object.entries(CITIES) as [key, c] (key)}
        <option value={key}>{c.name}</option>
      {/each}
    </select>
  </label>
  <label>
    Dataset
    <select value={dataset} disabled={datasetNames.length === 0} onchange={(event) => changeDataset(event.currentTarget.value)}>
      {#each datasetNames as name (name)}
        <option value={name}>{name}</option>
      {:else}
        <option value="">No results yet</option>
      {/each}
    </select>
  </label>
  <label>
    Algorithm
    <select value={algorithm} onchange={(event) => changeAlgorithm(event.currentTarget.value)}>
      {#each algorithms as name (name)}
        <option value={name}>{name.toUpperCase()}</option>
      {/each}
    </select>
  </label>
</div>

<div class="layout">
  <section>
    <h2>Trips <span class="muted">({total.toLocaleString("en-GB")})</span></h2>

    <div class="list" bind:this={listElement}>
      {#each trips as trip, i (trip.trajectoryId)}
        {@const number = page * PAGE_SIZE + i + 1}
        <button class="trip" class:active={selected?.trajectoryId === trip.trajectoryId} onclick={() => showTrip(trip, number)}>
          <strong>Trip {number}</strong>
          <small>{trip.gpsPoints ?? 0} GPS points</small>
          {#if trip.status === "failed"}<small class="failed">Matching failed</small>{/if}
        </button>
      {:else}
        <p class="muted">{dataset ? "No trips found." : `No map matching results for ${CITIES[city].name} yet.`}</p>
      {/each}
    </div>

    <div class="pages">
      <button onclick={() => goToPage(page)} disabled={page === 0}>Previous</button>
      <span>
        Page
        <input
          inputmode="numeric"
          value={page + 1}
          onchange={(event) => {
            goToPage(Number(event.currentTarget.value));
            // Show the page we actually went to, e.g. 6202 if someone typed 99999
            event.currentTarget.value = String(page + 1);
          }}
        />
        of {pageCount}
      </span>
      <button onclick={() => goToPage(page + 2)} disabled={page + 1 >= pageCount}>Next</button>
    </div>
  </section>

  <section>
    <div class="legend">
      <span><i class="line" style:background={COLORS.truth}></i> True route</span>
      <span><i class="line" style:background={COLORS.matched}></i> Matched route</span>
      <span><i class="dot" style:border-color={COLORS.gps}></i> GPS points</span>
      <span class="muted">A road segment is one piece of road between two junctions.</span>
    </div>

    <div class="map" bind:this={mapElement}></div>

    {#if selected}
      <div class="details">
        <p><strong>Trip {selectedNumber}</strong></p>
        <p><strong>GPS points:</strong> {selected.gpsPoints ?? 0}</p>
        {#if trueCount > 0}
          <p><strong>True road segments:</strong> {found} of {trueCount} ({Math.round((found / trueCount) * 100)}%)</p>
        {/if}
      </div>
    {/if}
  </section>
</div>

<style>
  .page-header {
    margin-bottom: 16px;
  }

  h1 {
    margin: 0 0 4px;
    font-size: 1.5rem;
  }

  h2 {
    margin: 0 0 8px;
    font-size: 1rem;
  }

  p {
    margin: 0;
  }

  .page-header p,
  .muted {
    color: var(--color-text-muted);
  }

  .error {
    margin-bottom: 12px;
    color: var(--color-bad);
  }

  .controls {
    display: flex;
    gap: 24px;
    margin-bottom: 16px;
  }

  .controls label {
    display: flex;
    flex-direction: column;
    gap: 4px;
    font-size: 0.8rem;
    color: var(--color-text-muted);
  }

  select,
  button,
  input {
    padding: 6px 10px;
    border: 1px solid var(--color-border-strong);
    border-radius: var(--radius-sm);
    background: var(--color-surface);
    cursor: pointer;
  }

  .pages input {
    width: 70px;
    cursor: text;
  }

  button:disabled {
    opacity: 0.4;
    cursor: not-allowed;
  }

  .layout {
    display: grid;
    grid-template-columns: 280px 1fr;
    gap: 16px;
  }

  .list {
    height: calc(100vh - var(--header-height) - 300px);
    min-height: 400px;
    overflow-y: auto;
    display: flex;
    flex-direction: column;
    gap: 4px;
  }

  .trip {
    display: flex;
    flex-direction: column;
    text-align: left;
  }

  .trip.active {
    background: var(--color-primary-soft);
    border-color: var(--color-primary);
  }

  .trip small {
    color: var(--color-text-muted);
  }

  .trip .failed {
    color: var(--color-bad);
  }

  .pages {
    display: flex;
    justify-content: space-between;
    align-items: center;
    margin-top: 8px;
    font-size: 0.875rem;
  }

  .legend {
    display: flex;
    flex-wrap: wrap;
    gap: 6px 18px;
    margin-bottom: 8px;
    font-size: 0.875rem;
  }

  .legend .line {
    display: inline-block;
    width: 18px;
    height: 5px;
    vertical-align: middle;
  }

  .legend .dot {
    display: inline-block;
    width: 12px;
    height: 12px;
    border: 3px solid;
    border-radius: 50%;
    background: white;
    vertical-align: middle;
  }

  .map {
    width: 100%;
    height: calc(100vh - var(--header-height) - 300px);
    min-height: 400px;
    border: 1px solid var(--color-border);
    border-radius: var(--radius-lg);
  }

  .details {
    margin-top: 8px;
    font-size: 0.875rem;
  }
</style>