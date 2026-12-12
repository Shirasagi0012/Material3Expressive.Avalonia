import { afterEach, expect, it, vi } from 'vitest'
import { createRunPoll } from '../src/data/runPoll'

afterEach(() => vi.useRealTimers())

it('keeps the current failure when a superseded run resolves late', async () => {
  vi.useFakeTimers()
  let finish!: (value: string) => void
  const load = vi.fn(
    (_signal: AbortSignal) =>
      new Promise<string>((resolve) => {
        finish = resolve
      }),
  )
  const publish = vi.fn(),
    fail = vi.fn()
  const previous = createRunPoll(load, publish, fail)
  const first = previous.refresh()
  previous.stop()
  expect(load.mock.calls[0][0].aborted).toBe(true)
  const current = createRunPoll(
    async () => {
      throw Error('unavailable')
    },
    publish,
    fail,
  )
  await current.refresh()
  finish('old')
  await first
  previous.schedule()
  expect(vi.getTimerCount()).toBe(0)
  expect(publish).not.toHaveBeenCalled()
  expect(fail).toHaveBeenCalledExactlyOnceWith('Error: unavailable')
})

it('shares one pending request across timer and manual refresh, then retries', async () => {
  vi.useFakeTimers()
  let reject!: (error: Error) => void
  const load = vi
    .fn(async () => 'new')
    .mockImplementationOnce(
      () =>
        new Promise<string>((_, fail) => {
          reject = fail
        }),
    )
  const publish = vi.fn(),
    fail = vi.fn()
  const poll = createRunPoll(load, publish, fail)
  const first = poll.refresh()
  poll.schedule()
  await vi.advanceTimersByTimeAsync(5000)
  await poll.refresh()
  expect(load).toHaveBeenCalledTimes(1)
  reject(Error('busy'))
  await first
  expect(fail).toHaveBeenCalledExactlyOnceWith('Error: busy')
  await vi.advanceTimersByTimeAsync(4999)
  expect(load).toHaveBeenCalledTimes(1)
  await vi.advanceTimersByTimeAsync(1)
  expect(publish).toHaveBeenCalledExactlyOnceWith('new')
  poll.stop()
  expect(vi.getTimerCount()).toBe(0)
})
