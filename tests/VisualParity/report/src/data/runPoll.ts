export function createRunPoll<T>(
  load: (signal: AbortSignal) => Promise<T>,
  publish: (result: T) => void,
  fail: (message: string) => void,
) {
  const controller = new AbortController()
  const { signal } = controller
  let timer: ReturnType<typeof setInterval> | undefined
  let pending = false

  async function refresh() {
    if (pending || signal.aborted) return
    pending = true
    try {
      const result = await load(signal)
      if (!signal.aborted) publish(result)
    } catch (error) {
      if (!signal.aborted) fail(String(error))
    } finally {
      pending = false
    }
  }

  return {
    refresh,
    schedule() {
      if (!signal.aborted && timer === undefined)
        timer = setInterval(refresh, 5000)
    },
    stop() {
      controller.abort()
      clearInterval(timer)
    },
  }
}
