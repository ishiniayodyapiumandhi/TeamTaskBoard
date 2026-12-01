export function commentPayload(draft) {
  const content = draft.trim()
  if (!content || content.length > 2000) throw new Error('Enter a comment of 1–2000 characters.')
  return { content }
}

export function commentError(error) {
  if (error.problemType === 'urn:teamflow:comments-unavailable')
    return 'MySQL comments are disabled or not configured. Verify migration 0004 and restart the API with MySQL comments enabled.'
  if (error.status === 403) return 'You do not have permission to make this comment change.'
  return error.message
}
