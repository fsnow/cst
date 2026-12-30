using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CST.Avalonia.ViewModels;

namespace CST.Avalonia.Controls
{
    /// <summary>
    /// The text of a book's status bar: the page and paragraph references on the left, the book on the right.
    /// Its two children are TextBlocks, in that order. The panel sets their text, as <see cref="StatusBarFit"/>
    /// chooses for the width it is given. (#1181)
    /// </summary>
    public class BookStatusPanel : Panel
    {
        public static readonly StyledProperty<IReadOnlyList<StatusField>?> FieldsProperty =
            AvaloniaProperty.Register<BookStatusPanel, IReadOnlyList<StatusField>?>(nameof(Fields));

        public static readonly StyledProperty<string?> BookPathProperty =
            AvaloniaProperty.Register<BookStatusPanel, string?>(nameof(BookPath));

        public static readonly StyledProperty<string?> BookTitleProperty =
            AvaloniaProperty.Register<BookStatusPanel, string?>(nameof(BookTitle));

        /// <summary>What the references' labels stand for, for their tooltip.</summary>
        public static readonly StyledProperty<string?> LabelsTipProperty =
            AvaloniaProperty.Register<BookStatusPanel, string?>(nameof(LabelsTip));

        static BookStatusPanel()
        {
            AffectsMeasure<BookStatusPanel>(FieldsProperty, BookPathProperty, BookTitleProperty, LabelsTipProperty);
        }

        public IReadOnlyList<StatusField>? Fields
        {
            get => GetValue(FieldsProperty);
            set => SetValue(FieldsProperty, value);
        }

        public string? BookPath
        {
            get => GetValue(BookPathProperty);
            set => SetValue(BookPathProperty, value);
        }

        public string? BookTitle
        {
            get => GetValue(BookTitleProperty);
            set => SetValue(BookTitleProperty, value);
        }

        public string? LabelsTip
        {
            get => GetValue(LabelsTipProperty);
            set => SetValue(LabelsTipProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Children.Count != 2 || Children[0] is not TextBlock left || Children[1] is not TextBlock right)
                return base.MeasureOverride(availableSize);

            left.TextTrimming = right.TextTrimming = TextTrimming.None;
            right.IsVisible = true;

            var fields = Fields ?? Array.Empty<StatusField>();
            var path = BookPath ?? "";
            var title = BookTitle ?? "";
            var text = StatusBarFit.Choose(fields, path, title, availableSize.Width,
                s => WidthOf(left, s, availableSize.Height), s => WidthOf(right, s, availableSize.Height));

            // The bar is as tall as its full text at every width. Otherwise the book pane above it would change size
            // as the title comes and goes.
            WidthOf(right, path, availableSize.Height);
            var height = right.DesiredSize.Height;
            WidthOf(right, title, availableSize.Height);
            height = Math.Max(height, right.DesiredSize.Height);

            left.Text = text.Left;
            left.TextTrimming = TextTrimming.CharacterEllipsis;
            left.Measure(availableSize);

            right.Text = text.Right;
            right.IsVisible = text.Right.Length > 0;
            if (text.CutRight) right.TextTrimming = TextTrimming.CharacterEllipsis;
            right.Measure(availableSize.WithWidth(Math.Max(0, availableSize.Width - left.DesiredSize.Width)));

            // The left keeps the whole line, because the right may not be there to point at.
            var book = StatusBarFit.FullBook(path, title);
            ToolTip.SetTip(left, text.Shortened ? StatusBarFit.FullText(fields) + "\n" + book + "\n" + LabelsTip : LabelsTip);
            ToolTip.SetTip(right, text.Shortened ? book : null);

            return new Size(
                Math.Min(availableSize.Width, left.DesiredSize.Width + right.DesiredSize.Width),
                Math.Max(left.DesiredSize.Height, height));
        }

        // Every candidate text is measured in the children's fonts, so a font change means choosing again. The layout
        // doesn't bring it here by itself: a cut text keeps the size it was given.
        protected override void ChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            base.ChildrenChanged(sender, e);
            foreach (var child in e.OldItems?.OfType<TextBlock>() ?? Enumerable.Empty<TextBlock>())
                child.PropertyChanged -= OnChildPropertyChanged;
            foreach (var child in e.NewItems?.OfType<TextBlock>() ?? Enumerable.Empty<TextBlock>())
                child.PropertyChanged += OnChildPropertyChanged;
        }

        private void OnChildPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == TextBlock.FontSizeProperty || e.Property == TextBlock.FontFamilyProperty)
                InvalidateMeasure();
        }

        private static double WidthOf(TextBlock block, string text, double height)
        {
            block.Text = text;
            block.Measure(new Size(double.PositiveInfinity, height));
            return block.DesiredSize.Width;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Children.Count != 2) return base.ArrangeOverride(finalSize);

            var rightWidth = Math.Min(Children[1].DesiredSize.Width, finalSize.Width);
            Children[0].Arrange(new Rect(0, 0, finalSize.Width - rightWidth, finalSize.Height));
            Children[1].Arrange(new Rect(finalSize.Width - rightWidth, 0, rightWidth, finalSize.Height));
            return finalSize;
        }
    }
}
