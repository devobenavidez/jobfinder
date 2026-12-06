using JobFinder.Sources.ContractTests.Contract;
using JobFinder.Sources.Infrastructure;

namespace JobFinder.Sources.ContractTests.Infrastructure;

/// <summary>El chequeo "sin HTML" de la suite acepta las menciones y rechaza el marcado.</summary>
public sealed class MarkupTests
{
    [Theory]
    [InlineData("Use <div> and <script> tags")]
    [InlineData("Use List<string> and a<b")]
    [InlineData("Plain text")]
    public void SRC_005_suite_accepts_tag_mentions(string text) => Markup.Remains(text).Should().BeFalse();

    [Theory]
    [InlineData("Hello <p>world</p>")]
    [InlineData("Line<br>break")]
    [InlineData("Hola<o:p></o:p>")]
    [InlineData("<?xml version=\"1.0\"?>x")]
    [InlineData("&lt;p&gt;Hello&lt;/p&gt;")]
    [InlineData("Hi &#60;strong&#62;x")]
    public void SRC_005_suite_rejects_leftover_markup(string text) => Markup.Remains(text).Should().BeTrue();

    [Theory]
    [InlineData("<p>Write &lt;strong&gt;bold&lt;/strong&gt; text</p>")]
    [InlineData("&lt;p&gt;Write &amp;lt;strong&amp;gt;bold&amp;lt;/strong&amp;gt; text&lt;/p&gt;")]
    public void SRC_005_suite_accepts_escaped_markup_converted_as_content(string raw)
    {
        string text = HtmlText.ToPlainText(raw);

        text.Should().Be("Write <strong>bold</strong> text");
        Markup.Remains(text, raw).Should().BeFalse();
    }

    [Fact]
    public void SRC_005_suite_accepts_escaped_markup_whose_spaces_were_collapsed()
    {
        const string raw = "<p>Write &lt;strong&gt;very    bold&lt;/strong&gt; text</p>";
        string text = HtmlText.ToPlainText(raw);

        text.Should().Be("Write <strong>very bold</strong> text");
        Markup.Remains(text, raw).Should().BeFalse();
    }

    [Theory]
    [InlineData("&lt;p&gt;Hello&lt;/p&gt;", "<p>Hello</p>")]
    [InlineData("&lt;p&gt;Hello&lt;/p&gt;", "&lt;p&gt;Hello&lt;/p&gt;")]
    [InlineData("<p>Hello</p>", "<p>Hello</p>")]
    public void SRC_005_suite_rejects_escaped_description_left_unconverted(string raw, string text) =>
        Markup.Remains(text, raw).Should().BeTrue();
}
