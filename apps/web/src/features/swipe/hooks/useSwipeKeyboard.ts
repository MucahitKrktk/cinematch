import { useEffect } from 'react'
import { isEditableTarget, keyToCommand, type SwipeCommand } from '../model/keyboard'

/** Global shortcuts while Swipe is mounted: ← → ↑ and +. */
export function useSwipeKeyboard(onCommand: (command: SwipeCommand) => void, enabled: boolean) {
  useEffect(() => {
    if (!enabled) return
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.metaKey || event.ctrlKey || event.altKey || event.repeat || isEditableTarget(event.target)) return
      const command = keyToCommand(event.key)
      if (!command) return
      event.preventDefault()
      onCommand(command)
    }
    window.addEventListener('keydown', onKeyDown)
    return () => window.removeEventListener('keydown', onKeyDown)
  }, [onCommand, enabled])
}
