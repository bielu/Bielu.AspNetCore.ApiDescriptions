/** A line of the console's log: what went out, what came in, and notes such as connection changes. */
export type ConsoleLogEntry = {
  time: string
  dir: 'out' | 'in' | 'note'
  text: string
}

/** How many lines the log keeps; the oldest go first. */
export const MAX_LOG_ENTRIES = 200

/** How many characters of a message a log line shows; a whole `rpc.discover` document would bury the rest. */
export const MAX_LOG_TEXT = 600

/** The text a log line shows: the message, cut after `max` characters with a note of how many more there were. */
export const clipLogText = (text: string, max: number = MAX_LOG_TEXT): string =>
  text.length > max ? `${text.slice(0, max)} … (${text.length - max} more characters)` : text

/** Adds a line at the top of the log, newest first, dropping the oldest past `max`. */
export const appendLog = (
  entries: ConsoleLogEntry[],
  dir: ConsoleLogEntry['dir'],
  text: string,
  time: Date = new Date(),
  max: number = MAX_LOG_ENTRIES,
): void => {
  entries.unshift({ time: time.toLocaleTimeString(), dir, text: clipLogText(text) })
  if (entries.length > max) {
    entries.splice(max)
  }
}
