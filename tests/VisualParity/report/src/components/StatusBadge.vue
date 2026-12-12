<script setup lang="ts">
import { coverageLabels } from '../data/coverage'

defineProps<{ status: string }>()
const labels: Record<string, string> = {
  ...coverageLabels,
  error: 'Error',
  stable: 'Stable',
  unstable: 'Unstable',
  notChecked: 'Not checked',
}
</script>
<template>
  <span class="badge" :class="status">{{ labels[status] ?? status }}</span>
</template>
