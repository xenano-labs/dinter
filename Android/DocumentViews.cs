using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Text.Style;
using Android.Views;
using Android.Widget;
using Documentos;
using Uri = Android.Net.Uri;
using ColorStateList = Android.Content.Res.ColorStateList;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private const string Ink = "#17352E";
    private const string Muted = "#49645B";
    private const string Surface = "#FFFFFF";
    private const string Line = "#D5E0DB";
    private const string Canvas = "#F5F6F1";
    private const string Accent = "#00634A";
    private const string Gold = "#F5C568";
    private const string Soft = "#E8F1EA";

    private void AddBlocks(LinearLayout body, Block[] blocks)
    {
        int index = 0;
        bool wide = ReaderWidth >= 350;
        while (index < blocks.Length)
        {
            Block block = blocks[index++];
            if (wide && block.Type == "metric" && index < blocks.Length && blocks[index].Type == "metric")
            {
                var pair = Row();
                pair.SetGravity(GravityFlags.Top);
                pair.AddView(Render(block), new LinearLayout.LayoutParams(0, -2, 1) { RightMargin = Dp(8), BottomMargin = Dp(9) });
                pair.AddView(Render(blocks[index++]), new LinearLayout.LayoutParams(0, -2, 1) { BottomMargin = Dp(9) });
                body.AddView(pair);
            }
            else
            {
                var rendered=Render(block);
                if (_designerFrame==null && block.Type=="text" && block.Id!=null) _passages[block.Id]=rendered;
                body.AddView(rendered);
            }
        }
    }

    private View Render(Block block)
    {
        if (_designerFrame != null || _session!.Binding(block) is not { } link) return BuildBlock(block);
        var holder = Column();
        bool reactive = block.Type is "text" or "chart" or "progress";
        if (!reactive) holder.AddView(BuildBlock(block));
        void Update()
        {
            holder.Visibility = _session!.Shown(block) ? ViewStates.Visible : ViewStates.Gone;
            if (!reactive) return;
            holder.RemoveAllViews();
            var resolved = _session.Resolve(block);
            if (link.Artwork is { } bands) holder.AddView(new VectorStrip(this,bands),-1,Dp(64));
            holder.AddView(BuildBlock(resolved));
            if (_session.Explanation(block) is {Length:>0} trace)
                holder.AddView(Action(UiText.Get("LiveTrace"),()=>DialogContent(UiText.Get("LiveTrace"),Label(trace,14))));
            if(link.Cite is { } citation)
                holder.AddView(Action(UiText.Get("SourceShow"),()=>ShowEvidence(_publication!.Definition.Live!.Evidence!,citation)));
            if (link.Export == "text") holder.AddView(Action(UiText.Get("LiveReview"),()=>ReviewText(resolved.Text!,block.Id)));
        }
        Update();
        _refresh.Add(Update);
        return holder;
    }

    private View BuildBlock(Block block)
    {
        Block original = block;
        block = block with { Style = _session!.ReadingStyle(block) };
        View view = block.Type switch
        {
            "text" => TextContent(block),
            "group" => Group(block),
            "image" => ImageContent(block),
            "link" when block.Page is null && YouTubeVideo.FromLink(block.Url) is { } youtube =>
                Action(block.Title!, () => PlayYouTube(block, youtube)),
            "link" => Action(block.Title!, () => Follow(block), primary: block.Page is not null),
            "section" when _designerFrame is not null => DesignSection(block),
            "section" => Section(block),
            "selector" => Selector(block),
            "input" => Input(block),
            "metric" => Metric(block),
            "chart" => ChartView(block),
            "table" => Table(block),
            "tabs" when _designerFrame is not null => DesignTabs(block),
            "tabs" => Tabs(block),
            "progress" => Progress(block),
            "video" or "audio" when _designerFrame is not null => Label(block.Title!, bold: true),
            "video" => Video(block),
            "audio" when _session!.Binding(block)?.Sound != null => Label(block.Text!, 13),
            "audio" => Audio(block),
            _ => Label(block.Title ?? block.Type)
        };
        var styled = Styled(view, block.Style);
        return _designerFrame?.Invoke(original, styled) ?? styled;
    }

    private LinearLayout DesignSection(Block block)
    {
        var section = Column();
        section.AddView(Label(block.Title!, 16, true));
        AddBlocks(section, block.Blocks!);
        return section;
    }

    private LinearLayout DesignTabs(Block block)
    {
        var tabs = Column();
        foreach (var panel in block.Blocks!) tabs.AddView(Render(panel));
        return tabs;
    }

    private LinearLayout Group(Block block)
    {
        LinearLayout group = Column();
        var layout = block.Style?.Layout ?? new FlowLayout(Columns: 1);
        var blocks = layout.Reverse ? block.Blocks!.Reverse() : block.Blocks!;
        View[] children = blocks.Select(Render).ToArray();
        double density = Resources!.DisplayMetrics!.Density;
        int columns = 0;
        int gap = Dp(layout.Gap);
        PlaceChildren(ReaderWidth - 32);
        group.LayoutChange += (_, args) => PlaceChildren((args.Right - args.Left) / density);
        return group;

        void PlaceChildren(double width)
        {
            int fitting = layout.FittingColumns(width, children.Length);
            if (fitting == columns) return;
            columns = fitting;
            foreach (var child in children)
                if (child.Parent is ViewGroup parent) parent.RemoveView(child);
            group.RemoveAllViews();
            foreach (View[] chunk in children.Chunk(columns))
            {
                View row = chunk[0];
                if (columns > 1)
                {
                    var horizontal = new LinearLayout(this) { Orientation = Orientation.Horizontal, BaselineAligned = false, WeightSum = columns };
                    for (int i = 0; i < chunk.Length; i++)
                        horizontal.AddView(chunk[i], new LinearLayout.LayoutParams(0, -2, 1) { RightMargin = i + 1 == columns ? 0 : gap });
                    row = horizontal;
                }
                group.AddView(row, new LinearLayout.LayoutParams(-1, -2) { TopMargin = group.ChildCount == 0 ? 0 : gap });
            }
        }
    }

    private LinearLayout TextContent(Block block)
    {
        LinearLayout content = Column();
        bool heading = RichTextEditing.IsTitleText(block);
        if (!heading && block.Title is { } title) content.AddView(Label(title, 20, true, block.Style?.Foreground ?? Ink));
        TextView Paragraph(string text)
        {
            var label=Label(text,heading ? 20 : _flow ? 18 : 16,heading,style:block.Style);
            if (_flow && !heading)
            {
                label.SetLineSpacing(0,1.42f);
                if (block.Style?.FontFamily==null || block.Style.FontFamily=="Georgia")
                    label.SetTypeface(Typeface.Serif, label.Typeface?.Style ?? TypefaceStyle.Normal);
            }
            return label;
        }
        if (block.Spans is { Length: > 0 } spans)
        {
            var value = new SpannableStringBuilder();
            foreach (TextSpan span in RichTextEditing.RenderSpans(block))
            {
                int start = value.Length();
                value.Append(span.Text);
                int end = value.Length();
                if (start == end) continue;
                if (span.Bold == true || span.Italic == true)
                    value.SetSpan(new StyleSpan(span.Bold == true && span.Italic == true
                        ? TypefaceStyle.BoldItalic : span.Bold == true ? TypefaceStyle.Bold : TypefaceStyle.Italic),
                        start, end, SpanTypes.ExclusiveExclusive);
                if (span.Highlight == true) value.SetSpan(new BackgroundColorSpan(Color("#F4DD93")), start, end, SpanTypes.ExclusiveExclusive);
                if (span.Code == true) value.SetSpan(new TypefaceSpan("monospace"), start, end, SpanTypes.ExclusiveExclusive);
                if (span.Note is { } note)
                    value.SetSpan(new TextLink(()=>new global::Android.App.AlertDialog.Builder(this)
                        .SetMessage(note)!.SetPositiveButton(UiText.Get("Close"),(_,_)=>{})!.Show()),
                        start,end,SpanTypes.ExclusiveExclusive);
                else if (span.Page is not null || span.Url is not null)
                    value.SetSpan(new TextLink(() => Follow(new("link", Page: span.Page, Url: span.Url))),
                        start, end, SpanTypes.ExclusiveExclusive);
            }
            TextView label = Paragraph("");
            label.SetText(value, TextView.BufferType.Spannable);
            if (spans.Any(span => span.Page is not null || span.Url is not null || span.Note != null))
                label.MovementMethod = global::Android.Text.Method.LinkMovementMethod.Instance;
            content.AddView(label);
        }
        else if (block.Text is { } text) content.AddView(Paragraph(text));
        return content;
    }

    private sealed class TextLink(Action follow) : ClickableSpan
    {
        public override void OnClick(View widget) => follow();
    }

    private LinearLayout ChartView(Block block)
    {
        var chart = _session!.Chart(block);
        var panel = Column();
        panel.AddView(Label(block.Title!, 19, true));
        if (chart.Points.Count == 0) panel.AddView(Label(UiText.Get("PresentationEmptyChart"), 14));
        foreach (var point in chart.Points)
        {
            panel.AddView(Label($"{point.Label} · {point.Value}", 14));
            var track = new ChartTrack(this, chart.Zero, point, Color(Soft), Color(Ink),
                Color(point.Sign < 0 ? chart.NegativeColor : chart.PositiveColor));
            panel.AddView(track, new LinearLayout.LayoutParams(-1, Dp(14)) { BottomMargin = Dp(8) });
        }
        if (chart.HiddenRows > 0) panel.AddView(Label(UiText.Format("PresentationHiddenRows", chart.HiddenRows), 14));
        return panel;
    }

    private sealed class VectorStrip(Context context,VectorBand[] bands) : View(context)
    {
        protected override void OnDraw(global::Android.Graphics.Canvas canvas)
        {
            using var brush = new Paint { AntiAlias=true };
            foreach (var band in bands)
            {
                using var path = new global::Android.Graphics.Path();
                brush.Color=Color(band.Fill);
                path.MoveTo((float)(band.Points[0]*Width),(float)(band.Points[1]*Height));
                for (int i=2;i<band.Points.Length;i+=2)
                    path.LineTo((float)(band.Points[i]*Width),(float)(band.Points[i+1]*Height));
                path.Close();
                canvas.DrawPath(path,brush);
            }
        }
    }

    private sealed class ChartTrack(Context context, double zero, ChartPoint point,
        global::Android.Graphics.Color background, global::Android.Graphics.Color axis,
        global::Android.Graphics.Color fill) : View(context)
    {
        protected override void OnDraw(global::Android.Graphics.Canvas canvas)
        {
            using var brush = new Paint { Color = background };
            canvas.DrawRect(0, 0, Width, Height, brush);
            brush.Color = fill;
            canvas.DrawRect((float)(point.Start * Width), 0, (float)(point.End * Width), Height, brush);
            brush.Color = axis;
            float origin = Math.Max(0, Math.Min(Width - 1, (float)(zero * Width)));
            canvas.DrawRect(origin, 0, origin + 1, Height, brush);
        }
    }

    private LinearLayout ImageContent(Block block)
    {
        LinearLayout content = Column();
        byte[] bytes = _publication!.Resources[block.Resource!];
        var image = new ImageView(this) { ContentDescription = block.Text };
        image.SetAdjustViewBounds(true);
        if (DecodeImage(bytes, 2400) is { } bitmap)
        {
            image.SetImageBitmap(bitmap);
            content.AddView(image, -1, -2);
        }
        else content.AddView(Label(UiText.Get("NoImage")));
        content.AddView(Label(block.Text!, 13, color: Muted));
        return content;
    }

    private LinearLayout Section(Block block)
    {
        LinearLayout section = Column();
        var toggle = new ToggleButton(this) { TextOn = $"−  {block.Title}", TextOff = $"+  {block.Title}",
            Checked = block.Default == 1, Gravity = GravityFlags.CenterVertical | GravityFlags.Start };
        StyleAction(toggle, selectedFill: Soft);
        var body = Column();
        bool built = false;
        void Expand(bool expanded)
        {
            if (expanded && !built)
            {
                AddBlocks(body, block.Blocks!);
                built = true;
            }
            body.Visibility = expanded ? ViewStates.Visible : ViewStates.Gone;
        }
        toggle.CheckedChange += (_, args) => Expand(args.IsChecked);
        section.AddView(toggle);
        section.AddView(body);
        Expand(toggle.Checked);
        return section;
    }

    private LinearLayout Selector(Block block)
    {
        var panel = Column();
        var title = Label(block.Title!, 13, true, Muted);
        title.SetPadding(Dp(2), 0, 0, Dp(5));
        panel.AddView(title);
        var session = _session!;
        bool interactive = _designerFrame is null;
        panel.AddView(Choose(session.Options(block).Select(item => item.Label).ToArray(), session.Choice(block), index =>
        {
            if (!interactive || session.Choice(block) == index) return;
            session.Choose(block, index);
            Refresh();
        }, block.Title!));
        return panel;
    }

    private LinearLayout Metric(Block block)
    {
        LinearLayout panel = Column();
        panel.Background = Background(Surface, Line, 16);
        panel.SetPadding(Dp(14), Dp(13), Dp(14), Dp(13));
        TextView value = Label(_session!.Measure(block), 26, true, Accent);
        TextView caption = Label(block.Title!, 13, color: Muted);
        caption.SetPadding(0, 0, 0, Dp(4));
        if (_designerFrame is null) _refresh.Add(() => value.Text = _session.Measure(block));
        panel.AddView(caption);
        panel.AddView(value);
        return panel;
    }

    private LinearLayout Input(Block block)
    {
        var panel = Column();
        var heading = Row();
        if (block.Resource is { } path && DecodeImage(_publication!.Resources[path], 128) is { } bitmap)
        {
            var icon = new ImageView(this) { ImportantForAccessibility = ImportantForAccessibility.No };
            icon.SetImageBitmap(bitmap);
            heading.AddView(icon, new LinearLayout.LayoutParams(Dp(22), Dp(22)) { MarginEnd = Dp(8) });
        }
        heading.AddView(Label(block.Title!, 14, true, style: block.Style),
            new LinearLayout.LayoutParams(0, -2, 1));
        panel.AddView(heading, new LinearLayout.LayoutParams(-1, -2) { BottomMargin = Dp(6) });

        ReaderSession session = _session!;
        string current = session.Input(block);
        void Set(string value)
        {
            session.SetInput(block, value);
            Refresh();
        }
        if (block.InputKind is "checkbox" or "switch")
        {
            CompoundButton toggle = block.InputKind == "switch" ? new Switch(this) : new CheckBox(this);
            toggle.Checked = current == "true";
            toggle.SetMinimumHeight(Dp(48));
            toggle.ContentDescription = block.Title;
            toggle.CheckedChange += (_, args) => Set(args.IsChecked ? "true" : "false");
            panel.AddView(toggle);
        }
        else if (block.InputKind == "range")
        {
            double min = block.Minimum!.Value, max = block.Maximum!.Value;
            int ticks = session.Binding(block)?.Step is { } step ? (int)((max-min)/step) : 1000;
            var slider = new SeekBar(this) { Max = ticks, ContentDescription = block.Title };
            slider.SetMinimumHeight(Dp(48));
            slider.Progress = (int)Math.Round((double.Parse(current, System.Globalization.CultureInfo.InvariantCulture) - min) / (max - min) * slider.Max);
            var readout = Label(current, 13, color: Muted);
            slider.ProgressChanged += (_, args) =>
            {
                if (!args.FromUser) return;
                string text = session.Binding(block)?.Step is { } increment
                    ? (min + increment * (double)args.Progress).ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                    : (min + (max - min) * args.Progress / slider.Max).ToString("G12", System.Globalization.CultureInfo.InvariantCulture);
                readout.Text = text;
                Set(text);
            };
            panel.AddView(slider);
            panel.AddView(readout);
        }
        else
        {
            var field = SearchField(block.Placeholder ?? "");
            field.ContentDescription = block.Title;
            if (block.Style?.Foreground is { } foreground) field.SetTextColor(Color(foreground));
            if (block.Style is { } style) field.Background = FocusedField(style);
            field.SetFilters([new InputFilterLengthFilter(4096)]);
            field.InputType = block.InputKind switch
            {
                "number" => InputTypes.ClassNumber | InputTypes.NumberFlagDecimal | InputTypes.NumberFlagSigned,
                "email" => InputTypes.ClassText | InputTypes.TextVariationEmailAddress,
                "url" => InputTypes.ClassText | InputTypes.TextVariationUri,
                "tel" => InputTypes.ClassPhone,
                "date" => InputTypes.ClassDatetime | InputTypes.DatetimeVariationDate,
                "time" => InputTypes.ClassDatetime | InputTypes.DatetimeVariationTime,
                "multiline" => InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextFlagCapSentences,
                _ => InputTypes.ClassText
            };
            if (block.InputKind == "multiline")
            {
                field.SetSingleLine(false);
                field.SetMinLines(3);
                field.Gravity = GravityFlags.Top | GravityFlags.Start;
            }
            field.Text = current;
            if (_publication!.Definition.Version==3 && block.InputKind=="date")
                panel.AddView(Action("▦  "+block.Title,()=>
                {
                    if (!DateTime.TryParseExact(field.Text,new[]{"yyyy-MM-dd","dd/MM/yyyy"},
                        System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var date)) date=DateTime.Today;
                    var picker=new global::Android.App.DatePickerDialog(this,(_,ev)=>
                        field.Text=ev.Date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),
                        date.Year,date.Month-1,date.Day);
                    picker.Show();
                }));
            if (_publication.Definition.Version==3 && block.InputKind=="number" && block.Minimum is { } lo && block.Maximum is { } hi)
            {
                var slider=new SeekBar(this) { Max=10000, ContentDescription=block.Title };
                void Sync()
                {
                    if (double.TryParse(field.Text?.Replace(',','.'),System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,out double v) && double.IsFinite(v))
                        slider.Progress=(int)Math.Round((Math.Clamp(v,lo,hi)-lo)/(hi-lo)*slider.Max);
                }
                Sync();
                slider.ProgressChanged += (_,e)=> { if (e.FromUser) field.Text=(lo+(hi-lo)*e.Progress/slider.Max).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture); };
                field.TextChanged += (_,_)=>Sync();
                panel.AddView(slider);
            }
            field.TextChanged += (_, _) => Set(field.Text ?? "");
            if (block.Clearable)
            {
                var row = Row();
                var clear = Action("×", () => field.Text = "");
                clear.ContentDescription = UiText.Get("ClearInput");
                clear.Enabled = current.Length > 0;
                field.TextChanged += (_, _) => clear.Enabled = field.Text?.Length > 0;
                row.AddView(field, new LinearLayout.LayoutParams(0, -2, 1));
                row.AddView(clear, new LinearLayout.LayoutParams(Dp(48), -2) { MarginStart = Dp(6) });
                panel.AddView(row);
            }
            else panel.AddView(field);
        }
        if (block.Text is { } hint)
        {
            var note = Label(hint, 13, color: Muted);
            note.SetPadding(0, Dp(5), 0, 0);
            panel.AddView(note);
        }
        return panel;
    }

    private static Bitmap? DecodeImage(byte[] bytes, int limit)
    {
        using var bounds = new BitmapFactory.Options { InJustDecodeBounds = true };
        BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, bounds);
        int sample = 1;
        while (Math.Max(bounds.OutWidth, bounds.OutHeight) / sample > limit) sample *= 2;
        using var options = new BitmapFactory.Options { InSampleSize = sample };
        return BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, options);
    }

    private LinearLayout Tabs(Block block)
    {
        var panel = Column();
        var hosts = block.Blocks!.Select(Render).ToArray();
        void Select(int selected)
        {
            for (int i = 0; i < hosts.Length; i++)
                hosts[i].Visibility = i == selected ? ViewStates.Visible : ViewStates.Gone;
        }
        var session = _session!;
        int current = session.Tab(block);
        panel.AddView(Choose(block.Blocks!.Select(item => item.Title!).ToArray(), current,
            index => { session.OpenTab(block,index); Select(index); }, UiText.Get("Tab")));
        foreach (View host in hosts) panel.AddView(host);
        Select(current);
        return panel;
    }

    private LinearLayout Progress(Block block)
    {
        var panel = Column();
        panel.AddView(Label(block.Value is { } value ? $"{block.Title} · {value:0.##} / {block.Maximum:0.##}" : block.Title!));
        var bar = new ProgressBar(this, null, global::Android.Resource.Attribute.ProgressBarStyleHorizontal)
        {
            Max = 1000, Indeterminate = block.Value is null, ContentDescription = block.Title
        };
        if (block.Value is { } progress)
            bar.Progress = (int)Math.Round(1000 * (progress - block.Minimum!.Value) / (block.Maximum!.Value - block.Minimum.Value));
        panel.AddView(bar);
        return panel;
    }

    private LinearLayout Audio(Block block)
    {
        var panel = Column();
        panel.AddView(Label(block.Title!, 20, true));
        global::Android.Media.MediaPlayer? player = null;
        panel.AddView(Action(UiText.Get("PlayAudio"), () =>
        {
            try
            {
                if (player is null)
                {
                    string path = System.IO.Path.Combine(CacheDir!.AbsolutePath, $"{Guid.NewGuid():N}.wav");
                    try
                    {
                        System.IO.File.WriteAllBytes(path, _publication!.Resources[block.Resource!]);
                        using var recording = new Java.IO.File(path);
                        player = global::Android.Media.MediaPlayer.Create(this, Uri.FromFile(recording))
                            ?? throw new System.IO.IOException("Could not initialise audio.");
                        _audio.Add((player, path));
                    }
                    finally
                    {
                        if (player is null) System.IO.File.Delete(path);
                    }
                }
                if (player.IsPlaying) player.SeekTo(0);
                player.Start();
            }
            catch (Exception error) when (error is System.IO.IOException or Java.IO.IOException or UnauthorizedAccessException or
                Java.Lang.IllegalStateException or InvalidOperationException)
            {
                Toast.MakeText(this, UiText.Get("AudioPlaybackFailed"), ToastLength.Short)!.Show();
            }
        }));
        panel.AddView(Action(UiText.Get("StopAudio"), () =>
        {
            if (player is { IsPlaying: true })
            {
                player.Pause();
                player.SeekTo(0);
            }
        }));
        panel.AddView(Label(block.Text!, 14, color: Muted));
        return panel;
    }

    private LinearLayout Video(Block block)
    {
        var panel = Column();
        panel.AddView(Label(block.Title!, 20, true));
        panel.AddView(Label(UiText.Get(block.Resource is null ? "PlaybackOnline" : "AuthoringEmbeddedMedia"), 13, color: Muted));
        var video = new VideoView(this) { Visibility = ViewStates.Gone, ContentDescription = block.Title };
        var media = new MediaController(this);
        var play = Action(UiText.Get("Play"), () => { });
        OfflineVideo? offline = block.OfflineBytes.HasValue
            ? new OfflineVideo(block, System.IO.Path.Combine(FilesDir!.AbsolutePath, "OfflineVideos")) : null;
        string? stagedVideo = null;
        play.Click += async (_, _) =>
        {
            play.Enabled = false;
            play.Text = UiText.Get("OpeningVideo");
            video.Visibility = ViewStates.Visible;
            video.SetMediaController(media);
            try
            {
                if (block.Resource is { } name)
                {
                    if (stagedVideo is null)
                    {
                        string file = await OfflineVideo.StageEmbeddedAsync(_publication!.Resources[name], CacheDir!.AbsolutePath, CancellationToken.None);
                        if (!video.IsAttachedToWindow) { System.IO.File.Delete(file); return; }
                        _embeddedVideos.Add(stagedVideo = file);
                    }
                    video.SetVideoPath(stagedVideo);
                }
                else if (offline?.SavedPath is { } local) video.SetVideoPath(local);
                else video.SetVideoURI(Uri.Parse(block.Url!));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or Java.Lang.IllegalStateException)
            { ResetVideo(); }
        };
        video.Prepared += (_, _) =>
        {
            play.Visibility = ViewStates.Gone;
            video.Start();
        };
        video.Error += (_, args) =>
        {
            args.Handled = true;
            ResetVideo();
        };
        void ResetVideo()
        {
            video.Visibility = ViewStates.Gone;
            play.Text = UiText.Get("Play");
            play.Enabled = true;
            play.Visibility = ViewStates.Visible;
            Toast.MakeText(this, UiText.Get("VideoPlaybackFailed"), ToastLength.Short)!.Show();
        }
        panel.AddView(play);
        if (offline is not null)
        {
            string saveLabel = $"{UiText.Get("SaveOfflineVideo")} ({offline.Size})";
            var save = Action(saveLabel, () => { });
            save.Visibility = offline.SavedPath is null ? ViewStates.Visible : ViewStates.Gone;
            if (save.Visibility == ViewStates.Gone) play.Text = UiText.Get("PlayOfflineVideo");
            save.Click += async (_, _) =>
            {
                save.Enabled = false;
                try
                {
                    await offline.SaveAsync(CancellationToken.None);
                    if (!save.IsAttachedToWindow) return;
                    save.Visibility = ViewStates.Gone;
                    play.Text = UiText.Get("PlayOfflineVideo");
                }
                catch (Exception error) when (error is System.Net.Http.HttpRequestException or IOException or
                    InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
                {
                    if (save.IsAttachedToWindow)
                        Toast.MakeText(this, UiText.Get("OfflineVideoFailed"), ToastLength.Long)!.Show();
                }
                finally { if (save.IsAttachedToWindow) save.Enabled = true; }
            };
            panel.AddView(save);
        }
        panel.AddView(video, -1, Dp(220));
        if (!string.IsNullOrWhiteSpace(block.Text))
            panel.AddView(Label(block.Text, 14, color: Muted));
        _videos.Add(video);
        return panel;
    }

    private void Follow(Block block)
    {
        if (block.Page is { } id) Navigate(id);
        else if (ExternalDestination.TryCreate(block.Url, out var destination))
        {
            new global::Android.App.AlertDialog.Builder(this).SetTitle(UiText.Get("ExternalOpen"))!
                .SetMessage(destination.Warning)!.SetNegativeButton(UiText.Get("Cancel"), (_, _) => { })!
                .SetPositiveButton(UiText.Get("ExternalOpen"), (_, _) =>
                {
                    try { StartActivity(new Intent(Intent.ActionView, Uri.Parse(destination.Address.AbsoluteUri))); }
                    catch (ActivityNotFoundException) { Toast.MakeText(this, UiText.Get("NoLinkApplication"), ToastLength.Short)!.Show(); }
                })!.Show();
        }
        else Toast.MakeText(this, UiText.Get("ExternalBlocked"), ToastLength.Long)!.Show();
    }

    private void Refresh()
    {
        foreach (Action update in _refresh) update();
        _sounds.Refresh();
        if (_designerFrame == null && _passages.Count > 0) _scroll.Post(ObservePassages);
        if (_designerFrame == null && _speaker != null &&
            (_speaker.Visibility == ViewStates.Visible) != _sounds.HasVisibleCue) UpdateSpeaker();
        if (_session is { RememberAnswers:true } or { RememberNotes:true }) _session.SaveProgress();
    }

    private Spinner Choose(string[] options, int index, Action<int> changed, string label)
    {
        var adapter = new ArrayAdapter<string>(this, Resource.Layout.reader_select_item, options);
        adapter.SetDropDownViewResource(global::Android.Resource.Layout.SimpleSpinnerDropDownItem);
        var spinner = new Spinner(this) { Adapter = adapter, ContentDescription = label };
        spinner.Background = GetDrawable(Resource.Drawable.reader_select);
        spinner.SetPaddingRelative(Dp(12), 0, Dp(32), 0);
        spinner.SetMinimumHeight(Dp(48));
        spinner.SetSelection(index);
        spinner.ItemSelected += (_, args) => changed(args.Position);
        return spinner;
    }

    private View Styled(View view, BlockStyle? style)
    {
        var wrapper = style?.MaxWidth is { } width ? new WidthLimitedColumn(this, Dp(width)) : Column();
        var layout = new LinearLayout.LayoutParams(-1, -2);
        if (style?.MaxWidth is not null) layout.Gravity = GravityFlags.CenterHorizontal;
        if (style?.Margin is { } margin)
            layout.SetMargins(Dp(margin[3]), Dp(margin[0]), Dp(margin[1]), Dp(margin[2]));
        else layout.BottomMargin = Dp(9);
        wrapper.LayoutParameters = layout;
        if (style?.Padding is { } padding)
            wrapper.SetPadding(Dp(padding[3]), Dp(padding[0]), Dp(padding[1]), Dp(padding[2]));
        if (style?.Background is not null || style?.BorderWidth > 0)
            wrapper.Background = Background(style.Background, style.BorderColor, style.Radius ?? 0, style.BorderWidth ?? 0);
        wrapper.AddView(view, -1, -2);
        return wrapper;
    }

    private sealed class WidthLimitedColumn : LinearLayout
    {
        private readonly int _maximumWidth;

        public WidthLimitedColumn(global::Android.Content.Context context, int maximumWidth) : base(context)
        {
            Orientation = Orientation.Vertical;
            _maximumWidth = maximumWidth;
        }

        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            var mode = MeasureSpec.GetMode(widthMeasureSpec);
            if (mode == MeasureSpecMode.Unspecified || MeasureSpec.GetSize(widthMeasureSpec) > _maximumWidth)
                widthMeasureSpec = MeasureSpec.MakeMeasureSpec(_maximumWidth,
                    mode == MeasureSpecMode.Unspecified ? MeasureSpecMode.AtMost : mode);
            base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
        }
    }

    private GradientDrawable Background(string? fill, string? stroke, double radius, double strokeWidth = 1)
    {
        var background = new GradientDrawable();
        background.SetColor(fill is null ? global::Android.Graphics.Color.Transparent : Color(fill));
        if (stroke is not null && strokeWidth > 0) background.SetStroke(Dp(strokeWidth), Color(stroke));
        background.SetCornerRadius(Dp(radius));
        return background;
    }

    private LinearLayout Column() => new(this) { Orientation = Orientation.Vertical };
    private LinearLayout Row()
    {
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        return row;
    }

    private EditText SearchField(string hint)
    {
        var field = new EditText(this) { Hint = hint, ContentDescription = hint };
        field.Background = FocusedField();
        field.SetTextColor(Color(Ink));
        field.SetHintTextColor(Color(Muted));
        field.SetPadding(Dp(13), Dp(10), Dp(13), Dp(10));
        field.SetMinimumHeight(Dp(48));
        field.TextSize = 15;
        field.SetSingleLine(true);
        return field;
    }

    private int Dp(double value) => (int)Math.Round(value * Resources!.DisplayMetrics!.Density);

    private static Color Color(string value)
    {
        if (value.Length == 7) return global::Android.Graphics.Color.ParseColor(value);
        if (value.Length == 4) return global::Android.Graphics.Color.ParseColor($"#{value[1]}{value[1]}{value[2]}{value[2]}{value[3]}{value[3]}");
        return global::Android.Graphics.Color.ParseColor(value);
    }

    private static Typeface? LocalFont(string families, TypefaceStyle face)
    {
        // Android silently resolves an unknown name to the default face.
        var fallback = Typeface.DefaultFromStyle(face);
        foreach (string name in families.Split(',', StringSplitOptions.TrimEntries))
        {
            string alias = name.ToLowerInvariant() switch
            {
                "georgia" or "times new roman" => "serif",
                "courier new" or "consolas" => "monospace",
                "arial" or "helvetica" => "sans-serif",
                _ => name
            };
            var candidate = Typeface.Create(alias, face);
            if (alias == "sans-serif" || candidate != null && !candidate.Equals(fallback)) return candidate;
        }
        return fallback;
    }

    private TextView Label(string value, float size = 16, bool bold = false, string color = Ink, BlockStyle? style = null)
    {
        var label = new TextView(this) { Text = value, TextSize = (float)((style?.FontSize ?? size)*(_editorVisible ? 1 : _session?.Zoom ?? 1)) };
        label.SetTextColor(Color(style?.Foreground ?? color));
        var face = (bold || style?.FontWeight >= 600 ? TypefaceStyle.Bold : TypefaceStyle.Normal) |
            (style?.Italic == true ? TypefaceStyle.Italic : TypefaceStyle.Normal);
        label.SetTypeface(style?.FontFamily is { } family ? LocalFont(family, face) : Typeface.Default, face);
        label.TextAlignment = style?.Alignment?.ToLowerInvariant() switch
        {
            "center" => global::Android.Views.TextAlignment.Center,
            "right" => global::Android.Views.TextAlignment.TextEnd,
            _ => global::Android.Views.TextAlignment.TextStart,
        };
        return label;
    }

    private Button Action(string caption, Action handler, bool primary = false, bool gold = false)
    {
        var button = new Button(this) { Text = caption };
        StyleAction(button, primary, gold);
        button.Click += (_, _) => handler();
        return button;
    }

    private StateListDrawable FocusedField(BlockStyle? style = null)
    {
        var background = new StateListDrawable();
        string fill = style?.Background ?? Surface;
        double radius = style?.Radius ?? 13, width = style?.BorderWidth ?? 1;
        background.AddState([global::Android.Resource.Attribute.StateFocused], Background(fill, Accent, radius, Math.Max(width, 2)));
        background.AddState([], Background(fill, style?.BorderColor ?? Line, radius, width));
        return background;
    }

    private void StyleAction(Button button, bool primary = false, bool gold = false, string? selectedFill = null)
    {
        int enabled = global::Android.Resource.Attribute.StateEnabled;
        var fills = new StateListDrawable();
        fills.AddState([-enabled], Background("#E7ECE7", null, 13));
        fills.AddState([global::Android.Resource.Attribute.StateFocused], Background(
            gold ? Gold : primary ? Accent : Soft, gold ? Surface : Accent, 13, 2));
        if (selectedFill is not null)
            fills.AddState([global::Android.Resource.Attribute.StateChecked], Background(selectedFill, Accent, 13));
        fills.AddState([], Background(gold ? Gold : primary ? Accent : Surface, primary || gold ? null : Line, 13));
        button.TransformationMethod = null;
        button.BackgroundTintList = null;
        button.Background = new RippleDrawable(ColorStateList.ValueOf(Color(primary ? "#33FFFFFF" : "#2600634A")), fills, null);
        button.StateListAnimator = null;
        button.SetTextColor(new ColorStateList([[-enabled], []],
            [Color("#53645C").ToArgb(), Color(gold ? Ink : primary ? Surface : Accent).ToArgb()]));
        button.Typeface = Typeface.Create("sans-serif-medium", TypefaceStyle.Normal);
        button.TextSize = 14;
        button.SetPaddingRelative(Dp(12), Dp(8), Dp(12), Dp(8));
        button.SetMinWidth(0);
        button.SetMinimumWidth(0);
        button.SetMinHeight(Dp(48));
        button.SetMinimumHeight(Dp(48));
    }
}
