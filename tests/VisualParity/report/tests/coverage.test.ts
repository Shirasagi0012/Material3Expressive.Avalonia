import { expect, it } from 'vitest'
import { coverageStatuses } from '../src/data/schema'
import {
  coverageLabels,
  coverageSegments,
  coverageTotal,
  sampleCoverage,
  sumCoverage,
} from '../src/data/coverage'

const zero = Object.freeze({
  equal: 0,
  withinTolerance: 0,
  different: 0,
  notCompared: 0,
})

it('keeps field and image columns in the same order without execution errors', () => {
  expect(coverageStatuses.map((s) => coverageLabels[s])).toEqual([
    'Equal',
    'Within tolerance',
    'Different',
    'Not compared',
  ])
  const counts = {
    equal: 1,
    withinTolerance: 2,
    different: 4,
    notCompared: 1,
    errors: 2,
  }
  expect(coverageTotal(counts)).toBe(8)
  expect(coverageSegments(counts)).toEqual([
    { status: 'equal', width: '12.5%' },
    { status: 'withinTolerance', width: '25%' },
    { status: 'different', width: '50%' },
    { status: 'notCompared', width: '12.5%' },
  ])
})

it('sums category and image counts once and leaves the sample facts untouched', () => {
  const rasters = Object.freeze({ ...zero, withinTolerance: 2, equal: 1 })
  const sample = sampleCoverage({
    rasters,
    categories: {
      geometry: { ...zero, equal: 7 },
      text: { ...zero, different: 2 },
      motion: { ...zero, notCompared: 1 },
      properties: zero,
      mixed: { ...zero, notCompared: 4 },
    },
  })
  expect(sample).toEqual({
    equal: 8,
    withinTolerance: 2,
    different: 2,
    notCompared: 5,
  })
  expect(sumCoverage([Object.freeze(sample), sample])).toEqual({
    equal: 16,
    withinTolerance: 4,
    different: 4,
    notCompared: 10,
  })
})

it('keeps empty measurements at zero, including widths', () => {
  expect(sumCoverage([])).toEqual(zero)
  expect(coverageSegments(zero).map((s) => s.width)).toEqual([
    '0%',
    '0%',
    '0%',
    '0%',
  ])
})
