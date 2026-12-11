<script setup lang="ts">
import { onMounted, onUnmounted, ref, computed } from 'vue'
import { createRunPoll } from '../data/runPoll'
import { useRunFilter } from '../composables/useRunFilter'
import { listRuns } from '../data/artifacts'
import type { RunInfo } from '../data/schema'
const query = useRunFilter('q')
const runs = ref<RunInfo[]>([]),
  errors = ref<string[]>([]),
  loading = ref(true)
const visible = computed(() =>
  runs.value.filter((r) =>
    `${r.id} ${r.command}`.toLowerCase().includes(query.value.toLowerCase()),
  ),
)
const { refresh, schedule, stop } = createRunPoll(
  listRuns,
  (result) => {
    runs.value = result.runs
    errors.value = result.errors
    loading.value = false
  },
  (message) => {
    errors.value = [message]
    loading.value = false
  },
)
onMounted(() => {
  void refresh()
  schedule()
})
onUnmounted(stop)
</script>
<template>
  <main class="suite">
    <div class="page-heading">
      <div>
        <h1>Test runs</h1>
        <p>Choose a run to inspect captured facts and visual differences.</p>
      </div>
      <button @click="refresh">Refresh</button>
    </div>
    <div v-for="error in errors" :key="error" class="error-message">
      {{ error }}
    </div>
    <section class="panel">
      <div class="toolbar">
        <input
          v-model="query"
          type="search"
          placeholder="Filter runs…"
          aria-label="Filter runs"
        /><span>{{ visible.length }} runs</span>
      </div>
      <p v-if="loading">Loading runs…</p>
      <p v-else-if="!visible.length" class="empty">
        No runs found. Run parity tests to generate results.
      </p>
      <table v-else>
        <thead>
          <tr>
            <th>Run</th>
            <th>Started</th>
            <th>Command</th>
            <th>Cases</th>
            <th>State</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="run in visible" :key="run.key">
            <td>
              <RouterLink :to="`/runs/${run.key}`">{{ run.id }}</RouterLink>
            </td>
            <td>{{ new Date(run.startedAt).toLocaleString() }}</td>
            <td>{{ run.command }}</td>
            <td>{{ run.completedCases }} / {{ run.selectedCases }}</td>
            <td>
              {{
                run.state === 'running' ? 'Running / unfinished' : 'Completed'
              }}
            </td>
          </tr>
        </tbody>
      </table>
    </section>
  </main>
</template>
