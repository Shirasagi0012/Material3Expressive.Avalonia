<script setup lang="ts">
import { categories, coverageStatuses, type Summary } from '../data/schema'
import { coverageLabels, coverageTotal } from '../data/coverage'
import StatusBadge from './StatusBadge.vue'
defineProps<{ samples: Summary[]; selected: string }>()
defineEmits<{ select: [id: string] }>()
const imageLabels = coverageStatuses
  .map((s) => coverageLabels[s].toLowerCase())
  .join(' / ')
</script>
<template>
  <div class="table-scroll sample-overview">
    <table class="sample-table">
      <thead>
        <tr>
          <th>Sample · time (µs)</th>
          <th>Status</th>
          <th v-for="c in categories" :key="c">
            {{ c }}<small>different / not compared</small>
          </th>
          <th>
            Images<small>{{ imageLabels }}</small>
          </th>
        </tr>
      </thead>
      <tbody>
        <tr
          v-for="s in samples"
          :key="s.id"
          :class="{ selected: s.id === selected }"
        >
          <td>
            <button class="text-button" @click="$emit('select', s.id)">
              {{ s.id }}</button
            ><small
              >{{
                s.expectedTimeUs === s.actualTimeUs
                  ? s.expectedTimeUs
                  : `${s.expectedTimeUs ?? 'absent'} / ${s.actualTimeUs ?? 'absent'}`
              }}
              · {{ s.stage }}</small
            >
          </td>
          <td><StatusBadge :status="s.status" /></td>
          <td v-for="c in categories" :key="c">
            {{ s.categories[c].different }} / {{ s.categories[c].notCompared }}
          </td>
          <td v-if="coverageTotal(s.rasters)">
            {{
              coverageStatuses.map((status) => s.rasters[status]).join(' / ')
            }}
          </td>
          <td v-else>
            <small v-for="side in ['compose', 'avalonia'] as const" :key="side"
              >{{ side }}:
              {{
                s.collection[side]
                  ?.map((c) => `${c.id}: ${c.status}`)
                  .join(', ') || 'unrecorded'
              }}</small
            >
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
