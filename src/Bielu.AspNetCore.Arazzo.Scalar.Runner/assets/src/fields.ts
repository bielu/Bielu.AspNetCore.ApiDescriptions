/** An input as a form asks for it. */
export type Field = {
  name: string
  type: 'text' | 'password' | 'number' | 'boolean'
  /** The values to choose from, when there are only some. */
  options?: string[]
  required: boolean
  description?: string
}

/** The JSON Schema of a workflow's inputs, as far as a form needs it. */
export type InputsSchema = { properties?: Record<string, Record<string, unknown>>; required?: string[] }

/** .NET describes an enum by its names alone, without a `type`. */
const isTextChoice = (options: unknown): boolean => Array.isArray(options) && options.every((option) => option === null || typeof option === 'string')

/** A field per input when they are all plain values; `undefined` when one holds an object or array. */
export const fieldsOf = (schema: InputsSchema | undefined): Field[] | undefined => {
  const entries = Object.entries(schema?.properties ?? {})
  const result = entries.flatMap(([name, value]): Field[] => {
    const type = [value.type].flat().find((candidate) => candidate !== 'null') ?? (isTextChoice(value.enum) ? 'string' : undefined)
    const field = {
      name,
      options: Array.isArray(value.enum) ? value.enum.filter((option) => option !== null).map(String) : undefined,
      required: schema?.required?.includes(name) ?? false,
      description: typeof value.description === 'string' ? value.description : undefined,
    }
    switch (type) {
      case 'string':
        return [{ ...field, type: value.format === 'password' ? 'password' : 'text' }]
      case 'integer':
      case 'number':
        return [{ ...field, type: 'number' }]
      case 'boolean':
        return [{ ...field, type: 'boolean', options: field.options ?? ['true', 'false'] }]
      default:
        return []
    }
  })
  return result.length === entries.length ? result : undefined
}

/**
 * The inputs a form's values stand for: the ones ticked, each of the type its schema says. A form's controls only
 * know text.
 */
export const inputsOf = (fields: Field[], values: Record<string, unknown>, omitted: Record<string, boolean> = {}): Record<string, unknown> =>
  Object.fromEntries(
    fields
      .filter(
        ({ name, type, options }) =>
          !omitted[name] &&
          // An emptied text is still a text; an emptied number, boolean or choice is nothing.
          (values[name] !== '' || (!options && ['text', 'password'].includes(type))),
      )
      .map(({ name, type }) => {
        const value = values[name]
        if (typeof value !== 'string') {
          return [name, value]
        }
        if (type === 'boolean' && ['true', 'false'].includes(value)) {
          return [name, value === 'true']
        }
        // What isn't a number goes as it is: the operation says what is wrong with it.
        return type === 'number' && value.trim() && Number.isFinite(Number(value)) ? [name, Number(value)] : [name, value]
      }),
  )
