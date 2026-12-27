export interface Box { x: number; y: number; w: number; h: number }

/** Whether two boxes cover a part of each other. */
export const meet = (a: Box, b: Box): boolean => a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h;
