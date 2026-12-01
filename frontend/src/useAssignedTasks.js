import { useState } from 'react'
import { useResource } from './useResource'

export function useAssignedTasks(api) {
  const [revision, refresh] = useState(0)
  const result = useResource(api, '/api/tasks/mine', revision)
  return {
    ...result,
    error: result.status === 404
      ? 'The assigned-tasks endpoint is unavailable. Restart the API from the current TeamFlow checkout, then retry. ' + result.error
      : result.error,
    retry: () => refresh(value => value + 1),
  }
}
