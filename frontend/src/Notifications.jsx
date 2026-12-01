import React, { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { useResource } from './useResource'
import { Icon, State } from './ui'
import { pollNotifications } from './notificationPolling.js'

export const communicationEnabled = import.meta.env.VITE_COMMUNICATION_ENABLED === 'true'
const titles = { 'comment-added': 'New task comment', 'task-assigned': 'Task assigned',
  'task-completed': 'Task completed', 'task-status-changed': 'Task status changed',
  'task-deadline-changed': 'Task deadline changed', 'deadline-upcoming': 'Deadline approaching',
  'deadline-overdue': 'Task overdue' }

const taskLink = item => '/projects/' + item.projectId + '?task=' + item.taskId

export function NotificationBell({ api }) {
  const [state, setState] = useState({})
  const poll = useRef(null)
  useEffect(() => {
    const interval = Math.max(15, Math.min(120, Number(import.meta.env.VITE_NOTIFICATION_POLL_SECONDS) || 30)) * 1000
    const subscription = pollNotifications(
      signal => api('/api/communication/notifications', { signal }), setState, interval)
    poll.current = subscription
    const refresh = () => subscription.refresh()
    window.addEventListener('teamflow-inbox-changed', refresh)
    return () => {
      window.removeEventListener('teamflow-inbox-changed', refresh)
      subscription.stop()
      poll.current = null
    }
  }, [api])
  return <details className="shell-menu header-menu"><summary className="header-icon" aria-label="Notifications" title="Notifications">
    <Icon name="bell" />{state.data?.unread > 0 && <span className="header-count">{state.data.unread}</span>}</summary>
    <div className="panel notification-menu"><h2>Notifications</h2>
      {!state.data && !state.error && <State loading>Loading notifications…</State>}
      {state.error && <p role="alert">{state.error}</p>}
      {state.data?.items.length === 0 && <State>No notifications yet. Assignment, comment, and deadline updates appear here when enabled and applicable.</State>}
      {state.data?.unread > 0 && <button type="button" className="secondary" onClick={async () => {
        try { await api('/api/communication/notifications/read-all', { method: 'PUT' }); poll.current?.refresh() }
        catch (error) { setState({ error: error.message }) }
      }}>Mark all as read</button>}
      <ul className="report-list">{state.data?.items.slice(0, 5).map(item => <li key={item.id}>
        <Link to={taskLink(item)} onClick={event => { event.currentTarget.closest('details').open = false }}>
          {titles[item.action] || 'Task activity'}</Link>{!item.readAt && <span className="badge count">Unread</span>}
      </li>)}</ul>
      <div className="actions"><Link to="/notifications" onClick={event => { event.currentTarget.closest('details').open = false }}>View all</Link>
        {state.error && <button type="button" className="secondary" onClick={() => poll.current?.refresh()}>Retry</button>}</div>
    </div>
  </details>
}

export default function Notifications({ api }) {
  const [revision, refresh] = useState(0)
  const [before, setBefore] = useState(null)
  const [unreadOnly, setUnreadOnly] = useState(false)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const saving = useRef(false)
  const base = '/api/communication/notifications'
  const results = useResource(api, base + '?' + new URLSearchParams({
    unreadOnly, ...(before ? { before } : {}),
  }), revision)
  async function change(path, method) {
    if (saving.current) return
    saving.current = true
    setBusy(true); setError('')
    try {
      await api(base + path, { method })
      refresh(value => value + 1)
      window.dispatchEvent(new Event('teamflow-inbox-changed'))
    }
    catch (cause) { setError(cause.message) }
    finally { saving.current = false; setBusy(false) }
  }
  return <section className="panel"><h1>Notifications</h1>
    <div className="actions">
      <button className="secondary" disabled={busy} onClick={() => refresh(value => value + 1)}>Refresh</button>
      <button disabled={busy || !results.data?.unread} onClick={() => change('/read-all', 'PUT')}>Mark all as read</button>
      <label><input type="checkbox" checked={unreadOnly} onChange={event => {
        setUnreadOnly(event.target.checked); setBefore(null)
      }} />Unread only</label>
    </div>
    {results.loading && <State loading>Loading notifications…</State>}
    {(error || results.error) && <p role="alert">{error || results.error}</p>}
    {results.data && <p role="status">{results.data.unread} unread</p>}
    {results.data?.items.length === 0 && <State>No notifications on this page.</State>}
    <ul className="report-list">{results.data?.items.map(item => <li key={item.id}>
      <div><strong>{titles[item.action] || 'Task activity'}</strong>
        <p>{new Date(item.createdAt.endsWith('Z') ? item.createdAt : item.createdAt + 'Z').toLocaleString()}</p></div>
      <div className="actions">
        <Link to={'/projects/' + item.projectId + '?task=' + item.taskId}>Open task</Link>
        {!item.readAt && <button className="secondary" disabled={busy} onClick={() => change('/' + item.id + '/read', 'PUT')}>Mark read</button>}
        <button className="secondary" disabled={busy} onClick={() => change('/' + item.id, 'DELETE')}>Dismiss</button>
      </div>
    </li>)}</ul>
    <div className="actions">
      {before && <button className="secondary" onClick={() => setBefore(null)}>Latest</button>}
      {results.data?.nextBefore && <button className="secondary" onClick={() => setBefore(results.data.nextBefore)}>Older</button>}
    </div>
  </section>
}
