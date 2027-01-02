import { ruleSentence } from './actions.ts';
import type { DraftBranch } from './draft.ts';
import { keywords, quote, tell, type Sentence } from './sentenceParts.ts';

/** When a message is said in place of the usual one: one sentence for each condition. All of them must hold. */
export function branchSentences(b: Pick<DraftBranch, 'called' | 'said' | 'rules'>): Sentence[] {
  const called = (b.called ?? []).map((x) => x.text).filter((x) => x !== ''), said = (b.said ?? []).map((x) => x.text).filter((x) => x.trim() !== '');
  return [
    ...(called.length > 0 ? [tell('branchCalled', { tools: { or: called.map(quote) } })] : []),
    ...(said.length > 0 ? [tell('branchSaid', { texts: keywords(said, 'or') })] : []),
    ...(b.rules ?? []).map(ruleSentence).filter((x) => x !== null),
  ];
}
