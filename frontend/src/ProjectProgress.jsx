import React from 'react'
import { Link } from 'react-router-dom'
import { completionPercent, summarizeProjects } from './projectProgress.js'
import { useResource } from './useResource'
import { State } from './ui'

export default function ProjectProgress({ api, path = '/api/projects/progress' }) {
  const result = useResource(api, path)
  if (result.loading) return <State loading>Loading project progress…</State>
  if (result.error) return <p role="alert">{result.error}</p>
  if (!result.data.length) return <State>No projects to report on yet. <Link to="/projects?create=1">Create a project</Link></State>
  const { completed, pending } = summarizeProjects(result.data)
  return <section className="panel upcoming-panel" aria-labelledby="project-progress-title">
    <h2 id="project-progress-title">Project progress</h2>
    <p className="muted">{completed} completed · {pending} pending</p>
    <ul className="report-list">{result.data.map(project => <li key={project.id}>
      <div><Link to={'/projects/' + project.id}>{project.name}</Link>
        <p className="muted">{project.completedTasks} of {project.totalTasks} tasks complete</p></div>
      <div className="actions"><progress aria-label={'Completion for ' + project.name} max={100}
        value={completionPercent(project)} /><span>{completionPercent(project)}%</span></div>
    </li>)}</ul>
  </section>
}
