# Dinter web reader

Open **Dinter.html** in a modern browser, then choose **Open file** or drop a v2 `.dint`. Copy the HTML and your documents to a USB drive for offline reading. No setup, account, local server or earlier visit is needed. Some mobile file managers can only preview HTML. Try opening the file in a browser. The hosted option requires an initial connection.

**Umbra** is included in the HTML and as a separate sample. The landscape, animation, music and fictional data are original. Select Costa and both viewpoints to compare them. Open the second page for the animation and audio. The menu lets you download or reopen the example.

## Reading and privacy

- Use the contents panel, arrows and search. Ctrl+F or Cmd+F searches inside collapsed sections too. Enter immersive reading via the toolbar or menu. Press Escape or tap an empty area to restore the controls.
- When browser storage permits, Dinter remembers the reading position, selectors and table settings. Typed values and search queries stay in the current session. On shared devices choose **Forget and disable memory**. When storage is unavailable, export bookmarks before leaving.
- To switch devices, export the JSON, open the original document on the new device and import your bookmarks. The copy may have a different filename. Bookmarks contain labels, locations and the SHA-256 fingerprint. Avoid personal details in labels. A different file revision needs its own bookmarks.
- The portable viewer makes no network requests. External links and remote video require connectivity and explicit action. If an embedded format cannot play in the browser, save the media using the fallback link. Documents are unencrypted.
- The viewer interface follows the browser language for English and Spanish. Document content and units are preserved. Use an editor for authoring.

## Distribution and development

Download **Dinter-Web** from a successful Web reader workflow run or build from source. Extract the offline reader, example, static site and licenses. Serve the contents of `site/` over HTTPS for direct links such as `https://reader.example/index.html#src=./guide.dint`. The publisher hosts the referenced document. See [integration](INTEGRATION.md).

From the repository's `Web/` folder with Node.js 22 and npm, run the following.

```sh
npm ci --ignore-scripts
npm run build
npx playwright install chromium firefox webkit
npm test
npm run bench
npm run serve
```

Outputs go to `dist/`. The preview server uses `http://127.0.0.1:4189/view/`. Stop it before running tests, which also use ports 4187 and 4188. Playwright opens the final HTML by file URL. The benchmark measures five fresh profiles per case, including a 63 MiB expanded document. Reported JavaScript heap figures are estimates.

To recreate Umbra, run `dotnet build Tool -c Release` from the repository root, then `npm run example` in `Web/` with Playwright Chromium installed. The generator draws the landscape and animation in Canvas, encodes the video with FFmpeg and synthesizes PCM audio. The sample uses the repository license. Fonts vary by platform. Generate once per delivery and distribute identical bytes to preserve bookmark identity. The normal viewer build uses the checked-in sample and needs neither .NET nor FFmpeg.
