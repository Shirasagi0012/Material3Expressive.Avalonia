import { ref, shallowRef, watch, type Ref } from 'vue'
import { loadSample } from '../data/artifacts'
import type { CaseDocument, Sample } from '../data/schema'

export function useSampleHistory(
  run: Ref<string>,
  testCase: Ref<CaseDocument | undefined>,
  tab: Ref<string>,
  navigation: Ref<string>,
) {
  const allSamples = shallowRef<Sample[]>([]),
    historyLoading = ref(false),
    historyError = ref('')
  watch(
    [run, testCase, tab, navigation],
    async ([key, current, view, nav], [previousKey, previousCase], cleanup) => {
      historyLoading.value = false
      if (key !== previousKey || current !== previousCase) {
        allSamples.value = []
        historyError.value = ''
      }
      if (
        !current ||
        (view !== 'Trends' && view !== 'Trace' && nav !== 'Fields')
      )
        return
      const ids = Object.keys(current.samples)
      if (allSamples.value.length === ids.length) return

      const controller = new AbortController()
      cleanup(() => controller.abort())
      const { signal } = controller
      historyLoading.value = true
      historyError.value = ''
      try {
        const result: Sample[] = []
        const batchSize = 8
        for (let i = 0; i < ids.length; i += batchSize) {
          const batch = ids.slice(i, i + batchSize)
          const samples = await Promise.all(
            batch.map((id) => loadSample(key, current, id, signal)),
          )
          if (signal.aborted) return
          result.push(...samples)
        }
        allSamples.value = result
      } catch (e) {
        if (!signal.aborted) historyError.value = String(e)
      } finally {
        if (!signal.aborted) historyLoading.value = false
      }
    },
    { immediate: true },
  )
  return { allSamples, historyLoading, historyError }
}
