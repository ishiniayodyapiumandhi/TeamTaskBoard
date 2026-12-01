import { test } from 'node:test'
import assert from 'node:assert/strict'
import { commentPayload, commentError } from './taskDiscussion.js'
import { createApi } from './api.js'

test('posts trimmed plain text and preserves unavailable versus forbidden errors', async context => {
  const fetch = context.mock.method(globalThis, 'fetch', async (url, options) => {
    assert.equal(url.pathname, '/api/tasks/4/comments')
    assert.equal(options.method, 'POST')
    assert.deepEqual(JSON.parse(options.body), { content: '<b>Plain text</b>' })
    return Response.json({ type: 'urn:teamflow:comments-unavailable' }, { status: 503 })
  })
  const api = createApi({ getIdToken: async () => 'test' }, 'https://localhost:7237')
  await assert.rejects(api('/api/tasks/4/comments', { method: 'POST', body: commentPayload(' <b>Plain text</b> ') }),
    error => /migration 0004/.test(commentError(error)))
  assert.equal(fetch.mock.callCount(), 1)
  assert.match(commentError({ status: 403 }), /permission/)
  assert.throws(() => commentPayload('  '), /1–2000/)
})
