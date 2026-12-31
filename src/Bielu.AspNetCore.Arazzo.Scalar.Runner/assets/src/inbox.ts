/** What arrived on a connection that stays open for the run, for steps that receive it later, or wait for it. */
export type Inbox<T> = {
  push: (item: T) => void
  /** Nothing will arrive any more. What did can still be taken; after that, waiting fails with this. */
  fail: (error: Error) => void
  /** The first item `wanted` accepts, once there is one. It is taken out, unless `peek` leaves it for another step. */
  next: (wanted: (item: T) => boolean, signal: AbortSignal, peek?: boolean) => Promise<T>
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
    next: async (wanted, signal, peek = false) => {
      for (;;) {
        const index = items.findIndex(wanted)
        if (index >= 0) {
          return peek ? items[index]! : items.splice(index, 1)[0]!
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
