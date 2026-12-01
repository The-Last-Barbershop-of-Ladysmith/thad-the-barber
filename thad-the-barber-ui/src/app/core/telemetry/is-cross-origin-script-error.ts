const CROSS_ORIGIN_MESSAGE: string = 'Script error.';

/**
 * Browsers hide a cross-origin script's error and report only this message; Angular wraps the window's `ErrorEvent`
 * in an `Error`.
 */
export function isCrossOriginScriptError(error: unknown): boolean {
  return error instanceof Error && error.cause instanceof ErrorEvent && error.cause.message === CROSS_ORIGIN_MESSAGE;
}
