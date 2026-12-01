import test from 'node:test'
import assert from 'node:assert/strict'
import { pollNotifications } from './notificationPolling.js'

test('notification polling backs off, recovers and resumes normal intervals', async () => {
  let calls = 0
  let next
  const delays = []
  const states = []
  const poll = pollNotifications(async () => {
    if (++calls < 3) throw new Error('Temporary failure')
    return { unread: 2 }
  }, state => states.push(state), 15000, (callback, delay) => { next = callback; delays.push(delay) }, () => {})
  await Promise.resolve()
  await next()
  await next()
  assert.deepEqual(delays, [1000, 2000, 15000])
  assert.deepEqual(states.at(-1), { data: { unread: 2 } })
  poll.stop()
})

test('refresh coalesces while pending and cleanup aborts and suppresses stale results', async () => {
  let finish
  let calls = 0
  let requestSignal
  const states = []
  const poll = pollNotifications(signal => {
    requestSignal = signal
    calls++
    return new Promise(resolve => { finish = resolve })
  }, state => states.push(state), 15000)
  poll.refresh()
  poll.refresh()
  assert.equal(calls, 1)
  finish({ unread: 0 })
  await Promise.resolve()
  assert.equal(calls, 2)
  poll.stop()
  assert.equal(requestSignal.aborted, true)
  finish({ unread: 1 })
  await Promise.resolve()
  assert.deepEqual(states, [{ data: { unread: 0 } }])
})
