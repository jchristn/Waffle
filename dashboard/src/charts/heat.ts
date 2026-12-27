/** Shade of a value from 0 to 1. One hue from the surface up. It stops where the printed number would lose its contrast. */
export const heat = (share: number): string => `color-mix(in srgb, var(--series-1) ${Math.round((Number.isFinite(share) ? Math.max(0, Math.min(1, share)) : 0) * 45)}%, var(--surface))`;
