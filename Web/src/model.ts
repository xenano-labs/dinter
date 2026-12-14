export type Scalar = string | boolean | null;
export type Row = Record<string, Scalar>;
export type Field = {
  id: string;
  type: "text" | "number" | "boolean";
  unit?: string;
  label: string;
};
export type DataSet = { fields: Field[]; rows: Row[] };
export type Style = {
  foreground?: string;
  background?: string;
  borderColor?: string;
  borderWidth?: number;
  radius?: number;
  tableHeaderBackground?: string;
  fontSize?: number;
  fontWeight?: number;
  fontFamily?: string;
  italic?: boolean;
  maxWidth?: number;
  padding?: number[];
  margin?: number[];
  alignment?: string;
  layout?: {
    columns?: number;
    minimumWidth?: number;
    gap?: number;
    reverse?: boolean;
  };
};
export type Link = { url?: string; page?: string };
export type Span = Link & {
  text: string;
  bold?: boolean;
  italic?: boolean;
  code?: boolean;
  highlight?: boolean;
};
// Only the validated worker model reaches the renderer. Decimal cells retain their source text.
export type Block = Link & {
  type: string;
  id?: string;
  title?: string;
  text?: string;
  style?: Style;
  resource?: string;
  blocks?: Block[];
  spans?: Span[];
  options?: { label: string; value: Scalar }[];
  default?: number;
  initial?: string;
  inputKind?: string;
  placeholder?: string;
  clearable?: boolean;
  minimum?: number;
  maximum?: number;
  value?: number;
  dataset?: string;
  columns?: string[];
  filters?: { selector: string; field: string }[];
  details?: string[];
  sort?: boolean;
  compare?: boolean;
  search?: boolean;
  table?: string;
  field?: string;
  operation?: string;
  chart?: {
    category: string;
    value: string;
    positiveColor?: string;
    negativeColor?: string;
    limit?: number;
  };
};
export type Page = {
  id: string;
  title: string;
  hideTitle?: boolean;
  style?: Style;
  blocks: Block[];
};
export type Manifest = {
  format: string;
  version: number;
  title: string;
  description?: string;
  pages: Page[];
  data?: Record<string, DataSet>;
  theme?: { page?: Style; text?: Style; group?: Style };
};
export type Package = {
  manifest: Manifest;
  resources: Map<string, Blob>;
  hash: string;
};
export const MiB = 1024 * 1024,
  MAX = 64 * MiB;
export const fold = (s: string) =>
  s.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();
export function walk(
  blocks: Block[],
  visit: (b: Block, path: string) => void,
  base = "",
) {
  blocks.forEach((b, i) => {
    const path = base + "." + i;
    visit(b, path);
    if (b.blocks) walk(b.blocks, visit, path);
  });
}
