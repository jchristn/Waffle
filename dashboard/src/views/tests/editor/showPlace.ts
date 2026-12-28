/** Shows the nearest place of a form that is on screen, the field or what it belongs to, and puts the cursor there. */
export function showPlace(path: string, part: string): void {
  window.setTimeout(() => {
    let rest = path, target: HTMLElement | null = null;
    while (rest !== '' && !target) {
      target = document.querySelector<HTMLElement>(`.editor-form [data-path="${CSS.escape(rest)}"]`);
      const shorter = rest.replace(/([.#][\w-]*|\[\d+\])$/, '');
      rest = shorter === rest ? '' : shorter;
    }
    const place = target ?? document.getElementById(part);
    for (let box = place?.closest('details'); box; box = box.parentElement?.closest('details')) box.open = true;
    place?.scrollIntoView({ block: 'center' });
    place?.focus({ preventScroll: true });
  }, 40);
}
