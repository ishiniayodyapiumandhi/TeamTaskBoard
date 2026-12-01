import React, { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useResource } from './useResource'
import { State } from './ui'

export const invitationsEnabled = import.meta.env.VITE_INVITATIONS_ENABLED === 'true'

export function Invitations({ api, id, role }) {
  const [revision, refresh] = useState(0)
  const [link, setLink] = useState('')
  const [notice, setNotice] = useState({})
  const [busy, setBusy] = useState(false)
  const path = '/api/workspaces/' + id + '/invitations'
  const pending = useResource(api, path, revision)
  async function mutate(method, body, suffix = '') {
    setBusy(true); setNotice({})
    try {
      const result = await api(path + suffix, { method, body })
      setLink(result ? new URL('/invite#' + result.token, location.origin).href : '')
      setNotice({ success: result ? 'Invitation created. Share the link privately.' : 'Invitation cancelled.' })
      refresh(value => value + 1)
    } catch (error) { setNotice({ error: error.message }) }
    finally { setBusy(false) }
  }
  return <section className="panel upcoming-panel"><h2>Invite member</h2>
    <form onSubmit={event => { event.preventDefault(); mutate('POST', Object.fromEntries(new FormData(event.currentTarget))) }}>
      <label>Email<input name="email" type="email" maxLength={255} required /></label>
      <label>Role<select name="role"><option>Member</option><option>Viewer</option>{role === 'Owner' && <option>Admin</option>}</select></label>
      <button disabled={busy}>Generate invite link</button>
    </form>
    {notice.error && <p role="alert">{notice.error}</p>}
    {notice.success && <p role="status">{notice.success}</p>}
    {link && <div><label>Private invitation link<input readOnly value={link} /></label>
      <button className="secondary" onClick={async () => {
        try { await navigator.clipboard.writeText(link); setNotice({ success: 'Link copied.' }) }
        catch { setNotice({ error: 'Copy the link directly from the field.' }) }
      }}>Copy link</button></div>}
    <h3>Pending invitations</h3>
    {pending.loading && <State loading>Loading invitations…</State>}
    {pending.error && <p role="alert">{pending.error}</p>}
    {pending.data?.length === 0 && <State>No pending invitations.</State>}
    {pending.data?.length > 0 && <ul className="report-list">{pending.data.map(invite => <li key={invite.id}>
      <span>{invite.email} · {invite.role}</span>{(role === 'Owner' || invite.role !== 'Admin') &&
        <button className="secondary" disabled={busy} onClick={() => mutate('DELETE', undefined, '/' + invite.id)}>Cancel invitation</button>}
    </li>)}</ul>}
  </section>
}

export function AcceptInvitation({ api, user }) {
  const navigate = useNavigate()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  return <section className="panel"><h1>Join a workspace</h1>
    <p>Use the verified Firebase email that received this invitation.</p>
    {error && <p role="alert">{error}</p>}
    <button disabled={busy} onClick={async () => {
      setBusy(true); setError('')
      try {
        await user.reload()
        if (!user.emailVerified) throw new Error('Verify your email in Profile settings, then reopen the invitation.')
        await user.getIdToken(true)
        const result = await api('/api/workspace-invitations/accept', {
          method: 'POST', body: { token: location.hash.slice(1) },
        })
        navigate('/workspaces/' + result.workspaceId, { replace: true })
      } catch (cause) { setError(cause.message) }
      finally { setBusy(false) }
    }}>{busy ? 'Accepting…' : 'Accept invitation'}</button>
  </section>
}
