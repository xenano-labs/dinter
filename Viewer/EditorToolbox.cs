using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Documentos.Viewer;

public partial class AuthoringView
{
    private Node InsertionPoint(Document document)
    {
        if (Selection is not { Page: >= 0 } selected) return new(0, [document.Pages[0].Blocks.Length]);
        if (selected.Path.Length == 0) return new(selected.Page, [document.Pages[selected.Page].Blocks.Length]);
        var current = GetBlock(document, selected);
        if (current.Type is "section" or "group") return new(selected.Page, [..selected.Path, current.Blocks!.Length]);
        return new(selected.Page, [..selected.Path[..^1], selected.Path[^1] + 1]);
    }

    private void InsertPreparedBlock(Document document, Block block, Node? placement = null)
    {
        var target = placement ?? _toolDestination ?? InsertionPoint(document);
        var destination = new Node(target.Page, [..target.Path]);
        Block[] Insert(Block[] siblings)
        {
            if (siblings is [var first] && first == AuthoringEditorSession.EmptyParagraph)
            {
                destination.Path[^1] = 0;
                return [block];
            }
            int index = destination.Path[^1];
            return [..siblings.AsSpan(0, index), block, ..siblings.AsSpan(index)];
        }
        var revised = ChangePage(document, destination.Page, page => page with
        {
            Blocks = destination.Path.Length == 1 ? Insert(page.Blocks) :
                ChangeBlocks(page.Blocks, destination.Path.AsSpan(0, destination.Path.Length - 1), parent =>
                    parent with { Blocks = Insert(parent.Blocks!) })
        });
        if (block.Type == "text" && string.IsNullOrWhiteSpace(block.Text) || block.Blocks is not null)
            revised = DocumentPresentation.Upgrade(revised);
        long size = _draft.AssetsFor(revised).Values.Sum(bytes => bytes.LongLength) +
            System.Text.Encoding.UTF8.GetByteCount(AuthoringDraft.Manifest(revised));
        if (size > Package.MaxTotal) throw new InvalidDataException(UiText.Format("AuthoringMediaTotalLimit", MiB(Package.MaxTotal)));
        Apply(revised, destination);
    }

    private void InsertHeading_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        string title = UiText.Get("AuthoringToolHeading");
        AppendBlock(new("text", Title: title, Text: title));
        CanvasText.Focus();
        CanvasText.SelectAll();
    });

    private void InsertSection_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        AppendBlock(new("section", Title: UiText.Get("AuthoringToolSection"), Blocks: [AuthoringEditorSession.EmptyParagraph]));
        if (Selection is { } section) SelectOnCanvas(new(section.Page, [..section.Path, 0]));
    });

    private void InsertTable_Click(object sender, RoutedEventArgs e) => InsertDataBlock(chart: false);
    private void InsertChart_Click(object sender, RoutedEventArgs e) => InsertDataBlock(chart: true);
    private void TableColumns_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        if (_tableDataset is { } dataset) ShowForm("AuthoringTableColumns", doc => AuthoringPresentation.Dataset(doc, dataset));
    });
    private void InsertAudio_Click(object sender, RoutedEventArgs e) => PickEmbeddedMedia(audio: true);
    private void InsertYouTube_Click(object sender, RoutedEventArgs e) => InsertVideoUrl(youtube: true);

    private void InsertVideo_Click(object sender, RoutedEventArgs e)
    {
        var choices = new ContextMenu { PlacementTarget = VideoTool, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        var local = new MenuItem { Header = UiText.Get("AuthoringEmbedVideo") };
        var online = new MenuItem { Header = UiText.Get("AuthoringLinkVideo") };
        local.Click += (_, _) => PickEmbeddedMedia(audio: false);
        online.Click += (_, _) => InsertVideoUrl(youtube: false);
        choices.Items.Add(local);
        choices.Items.Add(online);
        choices.IsOpen = true;
    }

    private void InsertVideoUrl(bool youtube) => Run(() =>
    {
        CommitEdits();
        var form = new StackPanel { Margin = new(18) };
        var title = new TextBox();
        var address = new TextBox();
        AddField(form, "AuthoringTitleLabel", title);
        AddField(form, youtube ? "AuthoringYouTubeAddress" : "AuthoringVideoAddress", address);
        var status = new TextBlock { Foreground = System.Windows.Media.Brushes.DarkRed };
        form.Children.Add(status);
        var dialog = ToolDialog(youtube ? "AuthoringToolYouTube" : "AuthoringLinkVideo", form, 500);
        DialogButton(form, "AuthoringToolInsert").Click += (_, _) =>
        {
            try
            {
                string url = address.Text.Trim();
                if (youtube && YouTubeVideo.FromLink(url) is null) throw new InvalidDataException(UiText.Get("AuthoringYouTubeAddress"));
                AppendBlock(new(youtube ? "link" : "video", Title: title.Text.Trim(), Url: url));
                dialog.DialogResult = true;
            }
            catch (Exception error) when (IsEditorError(error)) { status.Text = error.Message; }
        };
        dialog.ShowDialog();
    });

    private void PickEmbeddedMedia(bool audio) => Run(() =>
    {
        CommitEdits();
        var picker = new OpenFileDialog { Filter = audio ? "WAV (*.wav)|*.wav" : "MP4 (*.mp4)|*.mp4" };
        if (picker.ShowDialog(Window.GetWindow(this)) != true) return;
        var file = new FileInfo(picker.FileName);
        if (file.Length > Package.MaxResource) throw new InvalidDataException(UiText.Format("AuthoringMediaLimit", MiB(Package.MaxResource)));
        var document = _draft.Definition!;
        long estimatedSize = file.Length + _draft.AssetsFor(document).Values.Sum(bytes => bytes.LongLength) +
            System.Text.Encoding.UTF8.GetByteCount(AuthoringDraft.Manifest(document));
        var form = new StackPanel { Margin = new(18) };
        form.Children.Add(new TextBlock { Text = UiText.Format("AuthoringEmbedSize", MiB(file.Length), MiB(estimatedSize)),
            Margin = new(0, 0, 0, 9) });
        var title = new TextBox { Text = Path.GetFileNameWithoutExtension(file.Name) };
        var description = new TextBox { AcceptsReturn = true, MinHeight = 75 };
        AddField(form, "AuthoringTitleLabel", title);
        AddField(form, audio ? "AuthoringMediaTranscript" : "AuthoringMediaDescription", description);
        var status = new TextBlock { Foreground = System.Windows.Media.Brushes.DarkRed };
        form.Children.Add(status);
        var dialog = ToolDialog(audio ? "AuthoringToolAudio" : "AuthoringEmbedVideo", form, 550);
        DialogButton(form, "AuthoringToolInsert").Click += (_, _) =>
        {
            try
            {
                InsertEmbeddedMedia(file.FullName, audio, title.Text.Trim(), description.Text.Trim());
                dialog.DialogResult = true;
            }
            catch (Exception error) when (IsEditorError(error)) { status.Text = error.Message; }
        };
        dialog.ShowDialog();
    });

    internal void InsertEmbeddedMedia(string path, bool audio, string title, string description)
    {
        CommitEdits();
        string extension = audio ? ".wav" : ".mp4";
        using var stream = File.OpenRead(path);
        if (!string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase) || stream.Length > Package.MaxResource)
            throw new InvalidDataException(UiText.Format("AuthoringMediaLimit", MiB(Package.MaxResource)));
        string resource = $"recursos/{Guid.NewGuid():N}{extension}";
        byte[] content = new byte[(int)stream.Length];
        stream.ReadExactly(content);
        Package.ValidateResource(resource, content);
        var media = new AuthoringAttachment(Path.GetFileName(path), null, resource, audio ? "audio/wav" : "video/mp4", content);
        _draft.Attach(media);
        try
        {
            var document = audio ? _draft.Definition! : DocumentPresentation.Upgrade(_draft.Definition!);
            InsertPreparedBlock(document, new(audio ? "audio" : "video", Title: title, Text: Optional(description), Resource: resource));
        }
        finally { _draft.Detach(media); UpdateAttachments(); }
    }

    private static string MiB(long bytes) => (bytes / (1024d * 1024)).ToString("0.##", CultureInfo.CurrentCulture);

    private void InsertDataBlock(bool chart) => Run(() =>
    {
        CommitEdits();
        var (document, block) = AuthoringPresentation.CreateDataBlock(_draft.Definition!, chart);
        document = AuthoringPresentation.ChangeRow(document, block.Dataset!, 0, add: true);
        InsertPreparedBlock(document, block);
    });

    private async void ImportTable_Click(object sender, RoutedEventArgs e) => await ImportTableAsync(append: false);
    private async void ImportTableRows_Click(object sender, RoutedEventArgs e) => await ImportTableAsync(append: true);

    private async Task ImportTableAsync(bool append)
    {
        if (!Run(() => CommitEdits())) return;
        var placement = _toolDestination;
        var picker = new OpenFileDialog { Filter = "CSV, Excel (*.csv;*.xlsx;*.xls)|*.csv;*.xlsx;*.xls" };
        if (picker.ShowDialog(Window.GetWindow(this)) != true) return;
        var before = _draft.Definition;
        var selected = Selection;
        string path = picker.FileName;
        using var token = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            var sheets = await Task.Run(() => AuthoringSpreadsheet.Sheets(path, token.Token), token.Token);
            int sheet = 0;
            if (sheets.Length > 1)
            {
                var panel = new StackPanel { Margin = new(18) };
                var selector = new ComboBox { ItemsSource = sheets, SelectedIndex = 0 };
                AddField(panel, "AuthoringSpreadsheetSheet", selector);
                var modal = ToolDialog("AuthoringImportTable", panel, 435);
                DialogButton(panel, "AuthoringToolInsert").Click += (_, _) => modal.DialogResult = true;
                if (modal.ShowDialog() != true) return;
                sheet = selector.SelectedIndex;
            }
            var data = await Task.Run(() => AuthoringSpreadsheet.Read(path, sheet, token.Token), token.Token);
            CommitEdits();
            if (!ReferenceEquals(before, _draft.Definition) || !Equals(selected, Selection))
                throw new InvalidDataException(UiText.Get("AuthoringImportSelectionChanged"));
            ApplySpreadsheet(data, Path.GetFileNameWithoutExtension(path), append, placement);
        }
        catch (OperationCanceledException) { SetStatus(UiText.Get("AuthoringSendCancelled"), error: true); }
        catch (Exception error) when (IsEditorError(error) || error is ExcelDataReader.Exceptions.ExcelReaderException)
        { SetStatus(error.Message, error: true); }
    }

    internal void ApplySpreadsheet(Dataset incoming, string title, bool append) =>
        ApplySpreadsheet(incoming, title, append, null);

    private void ApplySpreadsheet(Dataset incoming, string title, bool append, Node? placement)
    {
        var document = _draft.Definition!;
        if (!append)
        {
            string id = "data-" + Guid.NewGuid().ToString("N");
            var data = new Dictionary<string, Dataset>(document.Datasets, StringComparer.Ordinal) { [id] = incoming };
            InsertPreparedBlock(document with { Data = data }, new("table", Id: "table-" + id[5..], Title: title,
                Dataset: id, Sort: true, Search: true), placement);
            return;
        }
        if (Selection is not { Path.Length: > 0 } focus || GetBlock(document, focus) is not { Dataset: { } key } block) return;
        var current = document.Datasets[key];
        var columns = current.Fields.Select(field => Array.FindIndex(incoming.Fields,
            candidate => string.Equals(field.Label, candidate.Label, StringComparison.OrdinalIgnoreCase))).ToArray();
        Dataset revised;
        if (current.Fields.Length == incoming.Fields.Length && columns.All(column => column >= 0) && columns.Distinct().Count() == columns.Length)
            revised = AuthoringSpreadsheet.Append(current, incoming, columns);
        else if (IsEmptyTemplate(document, block, current, key)) revised = incoming;
        else throw new InvalidDataException(UiText.Get("AuthoringSpreadsheetMatch"));
        var updated = document with { Data = new(document.Datasets, StringComparer.Ordinal) { [key] = revised } };
        Contract.Validate(updated);
        Apply(updated, focus);
    }

    private static bool IsEmptyTemplate(Document document, Block table, Dataset data, string key) =>
        table.Type == "table" && data.Fields.Select(field => field.Id).SequenceEqual(["category", "value"]) &&
        data.Rows.All(row => row.Count == 0) && table is { Columns: null, Details: null, Filters: null } &&
        !document.AllBlocks().Any(block => !ReferenceEquals(block, table) && (block.Dataset == key || block.Table == table.Id));

    internal void InsertLocalImage(string path)
    {
        CommitEdits();
        var image = AuthoringAttachment.Read(path, imagesOnly: true);
        _draft.Attach(image);
        try { InsertPreparedBlock(_draft.Definition!, new("image", Text: Path.GetFileNameWithoutExtension(image.Name), Resource: image.Resource)); }
        finally { _draft.Detach(image); UpdateAttachments(); }
    }

    private void InsertLink_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        CommitEdits();
        var document = _draft.Definition!;
        var form = new StackPanel { Margin = new Thickness(18) };
        var title = new TextBox();
        var pages = new ComboBox { ItemsSource = document.Pages, DisplayMemberPath = nameof(Page.Title), SelectedIndex = 0 };
        var url = new TextBox();
        AddField(form, "AuthoringTitleLabel", title);
        AddField(form, "AuthoringLinkPage", pages);
        AddField(form, "AuthoringLinkExternal", url);
        var status = new TextBlock { Foreground = System.Windows.Media.Brushes.DarkRed };
        form.Children.Add(status);
        var dialog = ToolDialog("AuthoringToolLink", form, 480);
        var insert = DialogButton(form, "AuthoringToolInsert");
        insert.Click += (_, _) =>
        {
            try
            {
                string destination = url.Text.Trim();
                var link = destination.Length == 0
                    ? new Block("link", Title: title.Text.Trim(), Page: ((Page)pages.SelectedItem).Id)
                    : new Block("link", Title: title.Text.Trim(), Url: destination);
                InsertPreparedBlock(_draft.Definition!, link);
                dialog.DialogResult = true;
            }
            catch (Exception error) when (IsEditorError(error)) { status.Text = error.Message; }
        };
        dialog.ShowDialog();
    });

    private Window ToolDialog(string title, Panel body, double width) => new()
    {
        Owner = Window.GetWindow(this), Title = UiText.Get(title), Width = width, SizeToContent = SizeToContent.Height,
        MaxHeight = SystemParameters.WorkArea.Height - 80,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
        Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
    };

    private static void AddField(Panel form, string label, Control field)
    {
        form.Children.Add(new Label { Content = UiText.Get(label), Target = field });
        form.Children.Add(field);
    }

    private static Button DialogButton(Panel panel, string label)
    {
        var button = new Button { Content = UiText.Get(label), Margin = new(0, 0, 7, 4), HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.Add(button);
        return button;
    }

    private BlockStyle? _elementStyle;

    private void RefreshAttachedImageTool() => UseAttachedImage.Visibility =
        Attachments.SelectedItem is AuthoringAttachment { Resource: not null } ? Visibility.Visible : Visibility.Collapsed;

    private bool AttributeChanges => Attributes.Visibility == Visibility.Visible &&
        (ElementWidth.Text != Dimension(_elementStyle?.MaxWidth) || ElementFontSize.Text != Dimension(_elementStyle?.FontSize) ||
         ElementInk.Text != (_elementStyle?.Foreground ?? "") || ElementFill.Text != (_elementStyle?.Background ?? "") ||
         (ElementAlignment.SelectedValue as string ?? "") != (_elementStyle?.Alignment ?? ""));

    private BlockStyle? ReadAttributes()
    {
        var style = (_elementStyle ?? new()) with
        {
            MaxWidth = ReadDimension(ElementWidth.Text), FontSize = ReadDimension(ElementFontSize.Text),
            Foreground = Optional(ElementInk.Text), Background = Optional(ElementFill.Text),
            Alignment = Optional(ElementAlignment.SelectedValue as string ?? "")
        };
        return style == new BlockStyle() ? null : style;
    }

    private void ApplyAttributes_Click(object sender, RoutedEventArgs e) => Run(() => CommitEdits());

    private void WidthPreset_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        ElementWidth.Text = ((Button)sender).Tag as string ?? "";
        CommitEdits();
    });

    private static string Dimension(double? value) => value?.ToString(CultureInfo.CurrentCulture) ?? "";
    private static string? Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static double? ReadDimension(string value) => Optional(value) is not { } text ? null :
        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double result) && double.IsFinite(result)
            ? result : throw new InvalidDataException(UiText.Format("PresentationInvalidNumber", value));
}
