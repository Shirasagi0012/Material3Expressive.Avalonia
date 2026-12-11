import { computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'

export function useRunFilter(key: 'q' | 'suite' | 'status') {
  const route = useRoute()
  const router = useRouter()
  return computed({
    get: () => {
      const value = route.query[key]
      return typeof value === 'string' ? value : ''
    },
    set: (value: string) => {
      void router.replace({
        query: { ...route.query, [key]: value || undefined },
      })
    },
  })
}
