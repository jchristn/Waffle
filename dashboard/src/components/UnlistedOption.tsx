/**
 * The chosen value when the list does not have it. A browser shows the first entry of a list whose value matches none, as if
 * somebody had chosen that one. `text` says it in words where the value itself would be an id.
 */
export default function UnlistedOption({ value, listed, text }: { value: string; listed: readonly string[]; text?: string }) {
  return value === '' || listed.includes(value) ? null : <option value={value} disabled>{text ?? value}</option>;
}
