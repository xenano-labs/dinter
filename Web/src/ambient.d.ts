declare module "*validator.cjs" {
  const validate: (x: unknown) => boolean;
  export default validate;
}
declare const WORKER_SOURCE: string,
  EXAMPLE: string,
  HOSTED: boolean,
  ALLOWED_PARENTS: string[],
  WASM: string;
