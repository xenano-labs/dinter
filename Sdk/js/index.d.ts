export interface DinterDocument {
  manifest: Record<string, unknown>;
  manifestBytes: Uint8Array;
  resources: Map<string, Uint8Array>;
}

export declare class DinterError extends Error {}

export declare function readPackage(bytes: Uint8Array): DinterDocument;

export declare function pack(
  manifest: Record<string, unknown> | Uint8Array,
  resources?: ReadonlyMap<string, Uint8Array>,
): Uint8Array;
