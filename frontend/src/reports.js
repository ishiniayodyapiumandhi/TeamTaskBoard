export const percent = (part, total) => total ? Math.round(part * 100 / total) : 0

export function summarizeReport(tasks, projects, today) {
  const overdue = task => task.status !== 'Done' && task.dueDate && task.dueDate < today
  const counts = rows => ({ total: rows.length, completed: rows.filter(task => task.status === 'Done').length,
    overdue: rows.filter(overdue).length })
  const distribution = (field, values) => values.map(name => ({ name, value: tasks.filter(task => task[field] === name).length }))
  const groupDates = values => [...values.reduce((groups, date) => groups.set(date, (groups.get(date) || 0) + 1), new Map())]
    .sort(([left], [right]) => left.localeCompare(right)).map(([name, value]) => ({ name, value }))
  return {
    ...counts(tasks),
    projects: projects.map(project => ({ ...project, ...counts(tasks.filter(task => task.projectId === project.id)) })),
    statuses: distribution('status', ['To Do', 'In Progress', 'Done']),
    priorities: distribution('priority', ['Low', 'Medium', 'High']),
    deadlines: groupDates(tasks.filter(task => task.status !== 'Done' && task.dueDate >= today).map(task => task.dueDate)),
    creation: groupDates(tasks.filter(task => task.createdAt).map(task => task.createdAt.slice(0, 10))),
  }
}

export function reportCsv(projects) {
  const field = value => {
    const text = String(value)
    return '"' + (/^[\s]*[=+\-@]|^[\t\r\n]/.test(text) ? "'" + text : text).replaceAll('"', '""') + '"'
  }
  return [['Project', 'Tasks', 'Completed', 'Overdue', 'Completion %'],
    ...projects.map(row => [row.name, row.total, row.completed, row.overdue, percent(row.completed, row.total)])]
    .map(row => row.map(field).join(',')).join('\r\n')
}
