/** A sentence with technical words between backticks. Those words read from left to right in every language. */
export default function InlineCode({ text }: { text: string }) {
  return <>{text.split('`').map((part, i) => (i % 2 === 1 ? <code key={i} className="ltr">{part}</code> : part))}</>;
}
