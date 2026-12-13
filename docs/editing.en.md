# Edit a Dinter document directly

Open the editor and select **Content**. On Android, the reader's pencil opens the current document for editing or starts a draft if the tab is empty. On Windows and desktop, use the reader's editor action or open an editor tab. The visual controls work without a provider connection.

1. Select a page or block. Change its fields and select **Apply**, or switch views to commit the changes. Windows and Android offer a document tree. The desktop editor offers page and block pickers.
2. Select text and use **Bold**, **Italic**, **Code** or **Highlight**. Use **Text link** to enter a page ID or HTTP(S) URL. Clear the destination to remove a link from the selection.
3. Use **Move up**, **Move down** or **Group with next** to order and combine blocks. Use **Style** to set appearance and group columns and spacing. On Windows, select the document to find the theme commands. On Android, select a page.
4. Add a table or chart. Use **Dataset** to edit column labels, types and units or add a column. Add and select rows to edit their cells. Use **Chart** to choose a dataset, text category and numeric measure.
5. Use **Undo** or **Redo** and select **Preview** to check the document with the same renderer that opens the saved file. Save it as `.dint` and reopen it to continue editing.

Dinter keeps a local checkpoint of applied edits and removes it when you save. **Recover last draft** opens the most recent valid checkpoint from a previous session. Pending text in a field and the chat history are outside the checkpoint.

On Android, switching to edit another document lets you save, keep or discard the current draft. A kept draft opens again when you return to its document and select the pencil.

You can open and edit v1 documents. Themes, inline text links, blank text blocks and charts require Dinter 2.2 or newer. [Format specification](../Spec/FORMAT.en.md#native-presentation-in-version-2) · [Examples](../Examples/README.md)
