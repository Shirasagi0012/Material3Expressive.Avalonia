import { computed, ref, shallowRef, watchEffect, type Ref } from 'vue'
import { loadCase, loadEnvironment, loadSample } from '../data/artifacts'
import type { CaseDocument } from '../data/schema'

function useArtifact<T>(load: (signal: AbortSignal) => Promise<T> | undefined) {
  const data = shallowRef<T>(),
    loading = ref(false),
    error = ref('')
  watchEffect(async (cleanup) => {
    const controller = new AbortController()
    cleanup(() => controller.abort())
    const { signal } = controller
    data.value = undefined
    error.value = ''
    try {
      const request = load(signal)
      if (!request) return
      loading.value = true
      const result = await request
      if (!signal.aborted) data.value = result
    } catch (e) {
      if (!signal.aborted) error.value = String(e)
    } finally {
      if (!signal.aborted) loading.value = false
    }
  })
  return { data, loading, error }
}

export function useCase(run: Ref<string>, id: Ref<string>) {
  const { data, loading, error } = useArtifact((signal) =>
    Promise.all([
      loadCase(run.value, id.value, signal),
      loadEnvironment(run.value, id.value, signal),
    ]),
  )
  return {
    testCase: computed(() => data.value?.[0]),
    environment: computed(() => data.value?.[1]),
    loading,
    error,
  }
}

export function useSample(
  run: Ref<string>,
  testCase: Ref<CaseDocument | undefined>,
  id: Ref<string>,
) {
  const {
    data: sample,
    loading,
    error,
  } = useArtifact((signal) =>
    testCase.value && id.value
      ? loadSample(run.value, testCase.value, id.value, signal)
      : undefined,
  )
  return { sample, loading, error }
}
