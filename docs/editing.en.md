# Edit a Dinter document directly

## Start with your data

With the assistant connected, try “Create a .dint to compare delivery times. North takes 3 days, South 7 days and East 5 days.” Start with plain text and data, without a PDF. Open the [completed example in Spanish](../Examples/plazos/Plazos-de-entrega.dint), check the numbers, sort the table and select two options. Include any special conditions in your request.

You can add local PNG, JPEG, WAV and MP4 files. Review which images you allow the provider to receive. Save the document, reopen it and test media playback offline.

Choose Atlas, Folio or Grove for the document in presentation properties. A text block can use a title, subtitle, lead, body, callout or caption style. Preview the result and use Undo to restore the previous style.

Select **Editor** from the reader to edit the current document or start a draft. You can edit without connecting a provider. For help, connect a model under **AI provider** (under **⋮** on Android). **Authoring assistant** then appears on desktop or **AI** on Android.

In **Design** on Windows, drag a control from **Tools** onto the canvas. A line marks the insertion point. An outline marks a section or group that will receive the control. You can also click a tool to insert it next to the current selection. Select a block on the page to edit it or change its **Properties**. Drag the lower handle to resize a container. As it narrows, text wraps and columns reflow.

- **Table** opens an editable grid. **Import CSV or Excel** creates a table using the first row as headers. From an existing table, the same action appends rows if the headers match. For Excel files, choose a sheet. The import runs locally without AI.
- **Input**, **Selector**, **Progress**, **Metric** and **Tabs** insert interactive controls. Use **Properties** to configure inputs and options, calculate a metric from a table's visible rows or link table filters to inputs and selectors.
- Use **Image**, **Audio** and **Video** to add PNG/JPEG, WAV and MP4. Before embedding audio or video, Dinter shows the resource size and an estimate before compression. Save to see the file's final size. A **YouTube** link plays online.
- To ask an agent to extract information from a PDF, document or image, attach the file in **Authoring assistant** and enter your request. The chat includes the selected page or block as context and lets you review the proposal before applying it.

1. Select a page or block. Change its fields and select **Apply** or switch views to commit the changes. On Linux, drag from the side toolbox as on Windows. On Android, open **Toolbox** to insert and tap a block on the canvas to open its properties. Use **Document structure** to locate a block in a long document.
2. Use **Bold**, **Italic**, **Code** or **Highlight** to format the selection or the current paragraph. Windows displays the formatting as you type. Use **Text link** to choose a page or enter an external address. Leave both fields blank to remove the link. On Android and Linux you can enter a page ID or address directly.
3. Use **Move up**, **Move down** or **Group with next** to order and combine blocks. Use **Style** to set appearance and group columns and spacing. On Windows, select the document to find the theme commands. On Android, select a page.
4. Use **Dataset** to edit column labels, types and units or add a column. Use **Chart** to choose a dataset, text category and numeric measure.
5. Use **Undo** or **Redo** and select **Preview** to check the document with the same renderer that opens the saved file. Save it as `.dint` and reopen it to continue editing.

Dinter keeps a local checkpoint of applied edits and removes it when you save. **Recover last draft** opens the most recent valid checkpoint from a previous session. Pending text in a field and the chat history are outside the checkpoint.

On Android, switching to edit another document lets you save, keep or discard the current draft. A kept draft opens again when you return to its document and select **Editor**.

You can open and edit v1 documents. Themes, inline text links, blank text blocks and charts require Dinter 2.2 or newer. [Format specification](../Spec/FORMAT.en.md#native-presentation-in-version-2) · [Examples](../Examples/README.md)
