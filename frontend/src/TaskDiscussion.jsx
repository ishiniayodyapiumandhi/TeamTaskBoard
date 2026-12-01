import React, { useEffect, useRef, useState } from 'react'
import Comments from './Comments'
import { State } from './ui'
import { commentPayload, commentError } from './taskDiscussion.js'

function MySqlDiscussion({ api, taskId }) {
  const base = '/api/tasks/' + taskId + '/comments'
  const [before, setBefore] = useState(null)
  const [state, setState] = useState({})
  const [revision, refresh] = useState(0)
  const [editing, edit] = useState(null)
  const [draft, setDraft] = useState('')
  const [notice, setNotice] = useState({})
  const [busy, setBusy] = useState(false)
  const lock = useRef(false)
  const path = base + (before ? '?before=' + before : '')
  const data = state.path === path ? state.data : null
  const error = state.path === path ? state.error : null

  useEffect(() => {
    const controller = new AbortController()
    let timer
    const configured = Number(import.meta.env.VITE_COMMENT_POLL_SECONDS)
    const delay = Math.max(5, Math.min(120, configured || 15)) * 1000
    async function load() {
      try {
        const result = await api(path, { signal: controller.signal })
        if (!controller.signal.aborted) {
          setState({ path, data: result })
          if (!before) timer = setTimeout(load, delay)
        }
      } catch (cause) {
        if (!controller.signal.aborted) setState({ path, error: commentError(cause) })
      }
    }
    load()
    return () => { controller.abort(); clearTimeout(timer) }
  }, [api, path, before, revision])

  async function mutate(method, id) {
    if (lock.current) return
    lock.current = true
    setBusy(true); setNotice({})
    try {
      await api(base + (id ? '/' + id : ''), {
        method, body: method === 'DELETE' ? undefined : commentPayload(draft),
      })
      edit(null); setDraft('')
      if (method === 'POST') setBefore(null)
      refresh(value => value + 1)
      setNotice({ success: method === 'DELETE' ? 'Comment deleted.' : method === 'PUT' ? 'Comment updated.' : 'Comment posted.' })
    } catch (cause) {
      setNotice({ error: commentError(cause) })
      if ([401, 403, 404, 503].includes(cause.status)) refresh(value => value + 1)
    } finally { lock.current = false; setBusy(false) }
  }

  return <section className="comments" aria-label="Task comments">
    <h3>Discussion</h3>
    {!data && !error && <State loading>Loading comments…</State>}
    {error && <div><p role="alert">{error}</p><button className="secondary" onClick={() => { setState({}); refresh(value => value + 1) }}>Retry</button></div>}
    {notice.error && <p role="alert">{notice.error}</p>}{notice.success && <p role="status">{notice.success}</p>}
    {data?.items.length === 0 && <State>No comments on this page.</State>}
    {data?.items.length > 0 && <ul className="comment-list">{data.items.map(item => <li key={item.id}>
      <span className="symbol" aria-hidden="true">{item.authorName?.trim().slice(0, 1).toUpperCase() || '?'}</span>
      <div className="bubble"><div className="comment-meta"><strong>{item.authorName}</strong>
        <time dateTime={item.createdAt}>{new Date(item.createdAt).toLocaleString()}</time>
        {item.updatedAt && <time dateTime={item.updatedAt}>Edited {new Date(item.updatedAt).toLocaleString()}</time>}</div>
        <p>{item.content}</p>
        <div className="actions">
          {item.canEdit && <button className="secondary" disabled={busy} onClick={() => { edit(item.id); setDraft(item.content); setNotice({}) }}>Edit</button>}
          {item.canDelete && <button className="danger" disabled={busy} onClick={() => {
            if (window.confirm('Delete this comment?')) mutate('DELETE', item.id)
          }}>Delete</button>}
        </div>
      </div>
    </li>)}</ul>}
    {(before || data?.nextBefore) && <div className="actions pagination">
      {before && <button className="secondary" disabled={busy} onClick={() => { setBefore(null); edit(null); setDraft('') }}>Latest comments</button>}
      {data?.nextBefore && <button className="secondary" disabled={busy} onClick={() => { setBefore(data.nextBefore); edit(null); setDraft('') }}>Older comments</button>}
    </div>}
    {data?.canPost && <form className="composer" onSubmit={event => {
      event.preventDefault(); mutate(editing ? 'PUT' : 'POST', editing)
    }}>
      <label>{editing ? 'Edit comment' : 'New comment'}<textarea rows={3} maxLength={2000} required disabled={busy}
        value={draft} onChange={event => setDraft(event.target.value)} /></label>
      <div className="actions"><button disabled={busy || !draft.trim()}>{busy ? 'Saving…' : editing ? 'Save comment' : 'Post comment'}</button>
        {editing && <button className="secondary" type="button" disabled={busy} onClick={() => { edit(null); setDraft('') }}>Cancel</button>}</div>
    </form>}
    {data && !data.canPost && <State>This discussion is read-only for your role.</State>}
  </section>
}

export default function TaskDiscussion(props) {
  if (import.meta.env.VITE_COMMENT_MODE === 'mysql') return <MySqlDiscussion {...props} />
  if (import.meta.env.VITE_COMMENT_MODE === 'firestore') return <Comments {...props} />
  return <section className="comments"><h3>Discussion</h3><State>Comments are disabled. MySQL comments require migration 0004 and local configuration.</State></section>
}
