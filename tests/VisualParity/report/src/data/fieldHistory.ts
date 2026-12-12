import { fields, type Sample, type Status } from './schema'

type HistoryEntry = {
  key: string
  point: string
  name: string
  sample: string
  status: Status
  different: number
  notCompared: number
}

export function fieldHistories(
  samples: readonly Pick<Sample, 'sample' | 'points'>[],
) {
  const entries = new Map<string, HistoryEntry>()
  for (const sample of samples) {
    for (const [point, observations] of Object.entries(sample.points)) {
      for (const { name, field } of fields(observations)) {
        // Both IDs may contain dots. Only the pair identifies a history.
        const key = JSON.stringify([point, name])
        let entry = entries.get(key)
        if (!entry) {
          entry = {
            key,
            point,
            name,
            sample: sample.sample,
            status: field.status,
            different: 0,
            notCompared: 0,
          }
          entries.set(key, entry)
        } else if (
          (entry.status === 'equal' && field.status !== 'equal') ||
          (entry.status !== 'different' && field.status === 'different')
        ) {
          // Jump to the first difference, otherwise the first non-equal observation.
          entry.sample = sample.sample
          entry.status = field.status
        }
        if (field.status === 'different' || field.status === 'notCompared')
          entry[field.status]++
      }
    }
  }
  return [...entries.values()]
}
