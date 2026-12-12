import { effectScope, nextTick, ref } from 'vue'
import { afterEach, expect, it, onTestFinished, vi } from 'vitest'
import { useCase, useSample } from '../src/composables/useCase'
import { useSampleHistory } from '../src/composables/useSampleHistory'

afterEach(() => vi.unstubAllGlobals())

function select() {
  // A response can already be in flight when abort() is called.
  const requests = new Map<
    string,
    { signal: AbortSignal; send: (body: object) => void }
  >()
  vi.stubGlobal(
    'fetch',
    (url: string, { signal }: RequestInit) =>
      new Promise<Response>((resolve) =>
        requests.set(url, {
          signal: signal!,
          send: (body) => resolve(Response.json(body)),
        }),
      ),
  )
  const run = ref('first'),
    id = ref('a'),
    sampleId = ref('one')
  const scope = effectScope()
  onTestFinished(() => scope.stop())
  const tab = ref('Details'),
    navigation = ref('Samples')
  const [detail, selection, history] = scope.run(() => {
    const detail = useCase(run, id)
    return [
      detail,
      useSample(run, detail.testCase, sampleId),
      useSampleHistory(run, detail.testCase, tab, navigation),
    ] as const
  })!
  const request = (path: string) => requests.get(`/api/runs/${path}`)!
  return {
    run,
    id,
    sampleId,
    detail,
    selection,
    history,
    tab,
    navigation,
    requests,
    request,
    scope,
  }
}

const index = {
  schemaVersion: 8,
  metadata: { id: 'a' },
  samples: { one: 'one.yaml', two: 'two.yaml' },
  sampleSummaries: [],
}
const sample = {
  schemaVersion: 8,
  case: 'a',
  sample: 'two',
  points: {},
  rasters: {},
  trace: {},
}

it('publishes a case and its environment together and ignores the previous run', async () => {
  const { run, request, requests, detail, selection, scope } = select()
  expect(requests.size).toBe(2)
  run.value = 'second'
  await nextTick()
  expect(request('first/files/cases/a/case.yaml').signal.aborted).toBe(true)
  expect(request('first/files/cases/a/environment.yaml').signal.aborted).toBe(
    true,
  )
  request('second/files/cases/a/case.yaml').send(index)
  request('first/files/cases/a/case.yaml').send({ schemaVersion: 7 })
  request('first/files/cases/a/environment.yaml').send({
    compose: { run: 'first' },
  })
  await new Promise((resolve) => setTimeout(resolve, 0))
  expect(detail.testCase.value).toBeUndefined()
  expect(detail.error.value).toBe('')
  expect(detail.loading.value).toBe(true)
  expect(selection.loading.value).toBe(false)
  request('second/files/cases/a/environment.yaml').send({
    compose: { run: 'second' },
  })
  await vi.waitFor(() => expect(detail.loading.value).toBe(false))
  expect(detail.environment.value?.compose?.run).toBe('second')
  expect(detail.testCase.value?.metadata.id).toBe('a')
  expect(selection.loading.value).toBe(true)
  scope.stop()
  expect(request('second/files/cases/a/one.yaml').signal.aborted).toBe(true)
})

it('keeps only the selected sample and clears stale errors and data on navigation', async () => {
  const { request, selection, sampleId, id, detail } = select()
  request('first/files/cases/a/case.yaml').send(index)
  request('first/files/cases/a/environment.yaml').send({})
  await vi.waitFor(() => expect(selection.loading.value).toBe(true))
  sampleId.value = 'two'
  await nextTick()
  expect(request('first/files/cases/a/one.yaml').signal.aborted).toBe(true)
  request('first/files/cases/a/two.yaml').send(sample)
  await vi.waitFor(() => expect(selection.sample.value?.sample).toBe('two'))
  request('first/files/cases/a/one.yaml').send({ ...sample, sample: 'one' })
  await new Promise((resolve) => setTimeout(resolve, 0))
  expect(selection.sample.value?.sample).toBe('two')
  sampleId.value = 'missing'
  await vi.waitFor(() =>
    expect(selection.error.value).toContain('Sample not found'),
  )
  expect(selection.sample.value).toBeUndefined()
  id.value = 'b'
  await nextTick()
  expect(selection.error.value).toBe('')
  expect(selection.loading.value).toBe(false)
  expect(detail.environment.value).toBeUndefined()
  request('first/files/cases/b/case.yaml').send(index)
  request('first/files/cases/b/environment.yaml').send({})
  await vi.waitFor(() => expect(detail.error.value).toContain('Case identity'))
  expect(detail.loading.value).toBe(false)
  expect(detail.testCase.value).toBeUndefined()
})

it('loads history on demand in ordered batches and reuses only the current case', async () => {
  const { request, requests, sampleId, id, tab, navigation, history, detail } =
    select()
  const ids = Array.from({ length: 9 }, (_, i) => 's' + i)
  const samples = Object.fromEntries(ids.map((key) => [key, key + '.yaml']))
  sampleId.value = ''
  request('first/files/cases/a/case.yaml').send({ ...index, samples })
  request('first/files/cases/a/environment.yaml').send({})
  await vi.waitFor(() => expect(detail.testCase.value).toBeDefined())
  expect(requests.size).toBe(2)
  navigation.value = 'Fields'
  await nextTick()
  expect(requests.size).toBe(10)
  expect(history.historyLoading.value).toBe(true)
  for (const key of ids.slice(0, 8).reverse())
    request('first/files/cases/a/' + key + '.yaml').send({
      ...sample,
      sample: key,
    })
  await vi.waitFor(() => expect(requests.size).toBe(11))
  const last = request('first/files/cases/a/s8.yaml')
  last.send({ ...sample, sample: 's8' })
  await vi.waitFor(() =>
    expect(history.allSamples.value.map((s) => s.sample)).toEqual(ids),
  )
  navigation.value = 'Samples'
  tab.value = 'Trends'
  await nextTick()
  expect(history.historyLoading.value).toBe(false)
  expect(request('first/files/cases/a/s8.yaml')).toBe(last)

  id.value = 'b'
  await nextTick()
  expect(history.allSamples.value).toEqual([])
  request('first/files/cases/b/case.yaml').send({
    ...index,
    metadata: { id: 'b' },
    samples,
  })
  request('first/files/cases/b/environment.yaml').send({})
  await vi.waitFor(() => expect(history.historyLoading.value).toBe(true))
  tab.value = 'Details'
  await nextTick()
  for (const key of ids.slice(0, 8)) {
    const pending = request('first/files/cases/b/' + key + '.yaml')
    expect(pending.signal.aborted).toBe(true)
    pending.send({ ...sample, case: 'b', sample: key })
  }
  await new Promise((resolve) => setTimeout(resolve, 0))
  expect(request('first/files/cases/b/s8.yaml')).toBeUndefined()
  expect(history.historyError.value).toBe('')
  expect(history.historyLoading.value).toBe(false)
  expect(history.allSamples.value).toEqual([])
})
