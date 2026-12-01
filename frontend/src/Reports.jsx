import React, { useState } from 'react'
import { useResource } from './useResource'
import { State } from './ui'
import { percent, reportCsv, summarizeReport } from './reports.js'

function Bars({ title, rows, max, unit = 'tasks' }) {
  const scale = max ?? Math.max(1, ...rows.map(row => row.value))
  return <section className="panel"><h2>{title}</h2>
    {!rows.some(row => row.value) ? <State>No matching data.</State> : <>
      <p className="muted">Scale: 0–{scale} {unit}</p>
      <ul className="report-bars">{rows.map(row => <li key={row.id ?? row.name}>
        <span>{row.name}</span><meter min={0} max={scale} value={row.value}
          aria-label={row.name + ' ' + unit} title={row.value + ' ' + unit} /><span>{row.value}</span>
      </li>)}</ul></>}
  </section>
}

function StatusChart({ rows, total }) {
  const colors = ['#66758d', '#6558d7', '#238669']
  let offset = 0
  return <section className="panel"><h2>Task status distribution</h2>
    {!total ? <State>No matching tasks.</State> : <>
      <svg viewBox="0 0 42 42" width="160" role="img" aria-label={'Task status: ' + rows.map(row => row.name + ' ' + row.value).join(', ')}>
        {rows.map((row, index) => {
          const length = row.value * 100 / total
          const start = offset
          offset += length
          return length > 0 && <circle key={row.name} cx="21" cy="21" r="15.9" fill="none" stroke={colors[index]} strokeWidth="6"
            pathLength="100" strokeDasharray={length + ' ' + (100 - length)} strokeDashoffset={-start} transform="rotate(-90 21 21)">
            <title>{row.name}: {row.value}</title></circle>
        })}
      </svg>
      <ul className="report-list">{rows.map((row, index) => <li key={row.name}>
        <span><span className="chart-swatch" style={{ background: colors[index] }} />{row.name}</span><strong>{row.value}</strong></li>)}</ul>
    </>}
  </section>
}

export default function Reports({ api, workspaceId }) {
  const [filters, setFilters] = useState({})
  const query = new URLSearchParams(Object.entries(filters).filter(([, value]) => value))
  if (workspaceId) query.set('workspaceId', workspaceId)
  const base = '/api/reports/analytics'
  const options = useResource(api, base + '?' + new URLSearchParams({ ...(workspaceId ? { workspaceId } : {}), optionsOnly: true }))
  const result = useResource(api, base + '?' + query)
  const data = result.data
  const summary = data && summarizeReport(data.tasks, data.projects.filter(project =>
    !filters.projectId || String(project.id) === filters.projectId), data.today)
  function select(label, key, choices) {
    return <label>{label}<select value={filters[key] || ''} onChange={event => setFilters({ ...filters, [key]: event.target.value })}>
      <option value="">All</option>{choices.map(([value, text]) => <option key={value} value={value}>{text}</option>)}
    </select></label>
  }
  function download() {
    const url = URL.createObjectURL(new Blob([reportCsv(summary.projects)], { type: 'text/csv;charset=utf-8' }))
    const anchor = document.createElement('a')
    anchor.href = url; anchor.download = 'teamflow-project-report.csv'; anchor.click()
    setTimeout(() => URL.revokeObjectURL(url), 1000)
  }
  return <div className="analytics"><div className="page-heading"><p className="eyebrow">{workspaceId ? 'Workspace analytics' : 'Personal Projects'}</p>
    <h2>Reports</h2><p className="muted">Task snapshots. Date filters use creation dates in UTC; overdue means unfinished and due before today.</p></div>
    <div className="panel actions filters">
      {select('Project', 'projectId', (options.data?.projects || data?.projects || []).map(row => [row.id, row.name]))}
      {select('Assignee', 'assigneeId', (options.data?.assignees || data?.assignees || []).map(row => [row.id, row.name]))}
      {select('Status', 'status', ['To Do', 'In Progress', 'Done'].map(value => [value, value]))}
      {select('Priority', 'priority', ['Low', 'Medium', 'High'].map(value => [value, value]))}
      {select('Created in', 'days', [7, 30, 90].map(value => [value, 'Last ' + value + ' days']))}
      <button disabled={!summary} onClick={download}>Export project CSV</button>
    </div>
    {result.loading && <State loading>Loading analytics…</State>}
    {result.error && <p role="alert">{result.error}</p>}
    {summary && <>
      <div className="marketing-grid">{[['Projects', summary.projects.length], ['Matching tasks', summary.total],
        ['Completion rate', percent(summary.completed, summary.total) + '%'],
        ['Overdue', summary.overdue + ' (' + percent(summary.overdue, summary.total) + '%)']].map(([label, value]) =>
        <section className="panel" key={label}><h2>{label}</h2><strong className="metric">{value}</strong></section>)}</div>
      <div className="analytics-grid">
        <StatusChart rows={summary.statuses} total={summary.total} />
        <Bars title="Priority distribution" rows={summary.priorities} />
        <Bars title="Project completion comparison" max={100} unit="percent"
          rows={summary.projects.map(row => ({ id: row.id, name: row.name, value: percent(row.completed, row.total) }))} />
        <Bars title="Upcoming deadlines by UTC date" rows={summary.deadlines} />
        <Bars title="Tasks created by UTC date" rows={summary.creation} />
        <section className="panel"><h2>Assigned workload</h2><p className="muted">Completed, pending and overdue counts describe the same assigned tasks.</p>
          <ul className="report-list">{data.assignees.map(person => {
            const workload = summarizeReport(data.tasks.filter(task => task.assigneeId === person.id), [], data.today)
            return workload.total > 0 && <li key={person.id}><strong>{person.name}</strong>
              <meter min={0} max={data.tasks.length} value={workload.total} aria-label={person.name + ' assigned tasks'} title={workload.total + ' assigned tasks'} />
              <span>{workload.total} assigned · {workload.completed} done · {workload.total - workload.completed} pending · {workload.overdue} overdue</span></li>
          })}</ul>{!data.tasks.some(task => task.assigneeId != null) && <State>No assigned tasks match.</State>}</section>
      </div>
      <p className="muted">Historical completion trends are unavailable: completion timestamps are not recorded.</p>
      <section className="panel report-table"><h2>Project performance</h2>
        {!summary.projects.length ? <State>No projects to report on.</State> :
          <table><thead><tr>{['Project', 'Tasks', 'Completed', 'Overdue', 'Completion'].map(label => <th scope="col" key={label}>{label}</th>)}</tr></thead>
            <tbody>{summary.projects.map(row => <tr key={row.id}><th scope="row">{row.name}</th><td>{row.total}</td>
              <td>{row.completed}</td><td>{row.overdue}</td><td>{percent(row.completed, row.total)}%</td></tr>)}</tbody></table>}
      </section>
    </>}
  </div>
}
