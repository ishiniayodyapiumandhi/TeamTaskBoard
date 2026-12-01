export function pollNotifications(load, publish, interval, schedule = setTimeout, cancel = clearTimeout) {
  let active = true
  let pending = false
  let refreshQueued = false
  let failures = 0
  let timer
  const controller = new AbortController()

  async function refresh() {
    if (!active) return
    if (pending) { refreshQueued = true; return }
    cancel(timer)
    pending = true
    try {
      const data = await load(controller.signal)
      if (active) publish({ data })
      failures = 0
    } catch (error) {
      if (active) publish({ error: error.message })
      failures++
    } finally {
      pending = false
      if (active && refreshQueued) {
        refreshQueued = false
        void refresh()
      } else if (active) {
        const delay = failures ? Math.min(interval, 1000 * 2 ** Math.min(failures - 1, 7)) : interval
        timer = schedule(refresh, delay)
      }
    }
  }

  void refresh()
  return {
    refresh,
    stop() {
      active = false
      cancel(timer)
      controller.abort()
    },
  }
}
