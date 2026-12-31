/** What arrived on a connection that stays open for the run, for steps that receive it later, or wait for it. */
export type Inbox<T> = {
  push: (item: T) => void
  /** Nothing will arrive any more. What did can still be taken; after that, waiting fails with this. */
  fail: (error: Error) => void
  /**
   * The first item `wanted` accepts, once there is one. It is taken out. With `seen` it is left for another step, and added
   * there: the next call with the same `seen` gives a later one.
   */
  next: (wanted: (item: T) => boolean, signal: AbortSignal, seen?: Set<unknown>) => Promise<T>
}

export const createInbox = <T>(): Inbox<T> => {
  const items: T[] = []
  const waiting = new Set<() => void>()
  let failure: Error | undefined
  const notify = () => waiting.forEach((wake) => wake())
  return {
    push: (item) => {
      items.push(item)
      notify()
    },
    fail: (error) => {
      failure ??= error
      notify()
    },
    next: async (wanted, signal, seen) => {
      for (;;) {
        const index = items.findIndex((item) => !seen?.has(item) && wanted(item))
        if (index >= 0) {
          if (!seen) {
            return items.splice(index, 1)[0]!
          }
          seen.add(items[index])
          return items[index]!
        }
        signal.throwIfAborted()
        if (failure) {
          throw failure
        }
        await new Promise<void>((resolve) => {
          const wake = () => {
            waiting.delete(wake)
            signal.removeEventListener('abort', wake)
            resolve()
          }
          waiting.add(wake)
          signal.addEventListener('abort', wake)
        })
      }
    },
  }
}
