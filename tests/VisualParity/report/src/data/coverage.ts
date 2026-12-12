import { coverageStatuses, type Coverage, type Summary } from './schema'

export const coverageLabels: Record<keyof Coverage, string> = {
  equal: 'Equal',
  withinTolerance: 'Within tolerance',
  different: 'Different',
  notCompared: 'Not compared',
}

export function sumCoverage(items: readonly Coverage[]): Coverage {
  const sum: Coverage = {
    equal: 0,
    withinTolerance: 0,
    different: 0,
    notCompared: 0,
  }
  for (const item of items)
    for (const status of coverageStatuses) sum[status] += item[status]
  return sum
}

// Run entries also count empty points and samples. The detail view has only
// recorded fields and images, so use the published run coverage on the run page.
export function sampleCoverage(
  sample: Pick<Summary, 'categories' | 'rasters'>,
) {
  return sumCoverage([sample.rasters, ...Object.values(sample.categories)])
}

export function coverageTotal(coverage: Coverage) {
  return coverageStatuses.reduce((n, status) => n + coverage[status], 0)
}

export function coverageSegments(coverage: Coverage) {
  const total = coverageTotal(coverage)
  return coverageStatuses.map((status) => ({
    status,
    width: (total ? (coverage[status] / total) * 100 : 0) + '%',
  }))
}
