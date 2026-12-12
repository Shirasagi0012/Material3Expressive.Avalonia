import { expect, it } from 'vitest'
import { fieldHistories } from '../src/data/fieldHistory'
import {
  fields,
  groupFields,
  type Point,
  type Status,
} from '../src/data/schema'

function observation(name: string, status: Status): Point {
  return {
    status,
    role: 'item',
    parent: null,
    geometry: {
      [name]: {
        status,
        kind: 'number',
        unit: 'dip',
        space: 'local',
        definition: 'size',
        source: 'runtime',
      },
    },
  }
}

it('keeps dotted point and field identities distinct in history navigation', () => {
  const histories = fieldHistories([
    {
      sample: 'initial',
      points: {
        'a.b': observation('c', 'equal'),
        a: observation('b.c', 'notCompared'),
      },
    },
    { sample: 'end', points: { 'a.b': observation('c', 'different') } },
  ])
  expect(histories).toHaveLength(2)
  expect(histories[0]!.key).not.toBe(histories[1]!.key)
  expect(histories[0]).toMatchObject({
    point: 'a.b',
    name: 'c',
    sample: 'end',
    different: 1,
    notCompared: 0,
  })
  expect(histories[1]).toMatchObject({
    point: 'a',
    name: 'b.c',
    sample: 'initial',
    different: 0,
    notCompared: 1,
  })
})

it('counts every occurrence and navigates to the first difference or first non-equal sample', () => {
  const statuses: Status[] = [
    'equal',
    'notCompared',
    'notCompared',
    'different',
    'different',
  ]
  const samples = statuses.map((status, index) => ({
    sample: String(index),
    points: { box: observation('width', status) },
  }))
  expect(fieldHistories(samples.slice(0, 3))[0]).toMatchObject({
    sample: '1',
    status: 'notCompared',
    different: 0,
    notCompared: 2,
  })
  expect(fieldHistories(samples)[0]).toMatchObject({
    sample: '3',
    status: 'different',
    different: 2,
    notCompared: 2,
  })
})

it('groups visible fields in protocol order without empty categories', () => {
  const [row] = fields(observation('width', 'equal'))
  const groups = groupFields([
    { ...row!, name: 'color', category: 'mixed' },
    row!,
    { ...row!, name: 'height' },
  ])
  expect(groups.map((g) => g.category)).toEqual(['geometry', 'mixed'])
  expect(groups[0]!.rows.map((r) => r.name)).toEqual(['width', 'height'])
  expect(groupFields([])).toEqual([])
})
