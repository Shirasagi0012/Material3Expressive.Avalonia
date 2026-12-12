import { createApp } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { expect, it, vi } from 'vitest'
import { useRunFilter } from '../src/composables/useRunFilter'

it('edits one filter at a time without adding history or losing other query parameters', async () => {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/runs', component: {} }],
  })
  const app = createApp({}).use(router)
  await router.push('/runs?keep=1&q=first&q=second&status=different')
  const replace = vi.spyOn(router, 'replace')
  const [query, status] = app.runWithContext(() => [
    useRunFilter('q'),
    useRunFilter('status'),
  ])
  expect(query.value).toBe('')
  expect(status.value).toBe('different')
  query.value = 'a & b'
  await replace.mock.results[0].value
  expect(router.currentRoute.value.query).toEqual({
    keep: '1',
    q: 'a & b',
    status: 'different',
  })
  status.value = ''
  await replace.mock.results[1].value
  expect(router.currentRoute.value.query).toEqual({ keep: '1', q: 'a & b' })
  expect(status.value).toBe('')
})
