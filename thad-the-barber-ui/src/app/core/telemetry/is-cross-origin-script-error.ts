const CROSS_ORIGIN_MESSAGE: string = 'Script error.';

/**
 * A script from another origin (Google's sign-in) threw: browsers hide what happened and report only this message, with
 * no error object, so Angular wraps the window's `ErrorEvent` in an `Error`. Nothing the visitor did can fix it.
 */
export function isCrossOriginScriptError(error: unknown): boolean {
  return error instanceof Error && error.message === CROSS_ORIGIN_MESSAGE && error.cause instanceof ErrorEvent;
}
