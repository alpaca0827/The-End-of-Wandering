namespace WuwaScanner.App.Pages;

/// <summary>Common page shell with a title header and a scrollable body.</summary>
public abstract class PageBase : UserControl
{
    protected PageBase(string title, string subtitle)
    {
        Dock = DockStyle.Fill;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 78,
            BackColor = Theme.Background
        };

        var titleLabel = new Label
        {
            Text = title,
            AutoSize = true,
            Font = Theme.Font(19f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Location = new Point(0, 2)
        };
        var subtitleLabel = new Label
        {
            Text = subtitle,
            AutoSize = true,
            Font = Theme.Font(9.5f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(1, 40)
        };
        header.Controls.Add(titleLabel);
        header.Controls.Add(subtitleLabel);

        Body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Background,
            AutoScroll = true
        };

        Controls.Add(Body);
        Controls.Add(header);
    }

    protected Panel Body { get; }
    protected FlowLayoutPanel? Flow { get; set; }

    public virtual void OnActivated()
    {
    }

    protected void ShowError(string message)
    {
        MessageBox.Show(FindForm(), message, "The End of Wandering", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    protected static Label SectionLabel(string text, float size = 12f) => new()
    {
        Text = text,
        AutoSize = true,
        Font = Theme.Font(size, FontStyle.Bold),
        ForeColor = Theme.Text,
        BackColor = Color.Transparent,
        Margin = new Padding(0, 0, 0, 8)
    };
}
