using JobFinder.Sources.Infrastructure;

namespace JobFinder.Sources.ContractTests.Infrastructure;

public sealed class HtmlTextTests
{
    [Fact]
    public void SRC_005_html_to_text_keeps_paragraphs_and_decodes_entities()
    {
        const string html = "<h2>Role</h2><p>Build   APIs with <b>.NET</b> &amp; Angular&nbsp;22.</p>"
            + "<ul><li>Remote</li><li>LATAM</li></ul>Line<br>break<script>alert(1)</script><style>p{}</style>";

        string text = HtmlText.ToPlainText(html);

        text.Should().Be("Role\n\nBuild APIs with .NET & Angular 22.\n\n- Remote\n\n- LATAM\n\nLine\nbreak");
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("Plain text stays as is", "Plain text stays as is")]
    [InlineData("Less &lt;3 than", "Less <3 than")]
    [InlineData("Use List<string> and Dictionary<K, V>", "Use List<string> and Dictionary<K, V>")]
    [InlineData("Use List&lt;string&gt; daily", "Use List<string> daily")]
    [InlineData("if a<b and c>d then", "if a<b and c>d then")]
    public void SRC_005_plain_or_empty_input_is_preserved(string? input, string expected) =>
        HtmlText.ToPlainText(input).Should().Be(expected);

    [Fact]
    public void SRC_005_escaped_markup_inside_real_html_is_content()
    {
        // Límite aceptado: con HTML real, lo escapado es texto; puede verse una etiqueta, nunca se pierde texto.
        HtmlText.ToPlainText("<p>Hello</p>&lt;b&gt;x&lt;/b&gt;").Should().Be("Hello\n<b>x</b>");
    }

    [Theory]
    [InlineData("<p>Prevent XSS (&lt;script&gt; injection).</p><p>Benefits: remote</p>", "Prevent XSS (<script> injection).\n\nBenefits: remote")]
    [InlineData("<p>Vue SFC: &lt;template&gt; blocks</p><p>We offer: equity</p>", "Vue SFC: <template> blocks\n\nWe offer: equity")]
    [InlineData("Know &lt;script&gt; tags. Benefits: remote.", "Know <script> tags. Benefits: remote.")]
    [InlineData("&lt;p&gt;Know &lt;script&gt; tags&lt;/p&gt;&lt;p&gt;Benefits&lt;/p&gt;", "Know <script> tags\n\nBenefits")]
    public void SRC_005_escaped_tag_mentions_are_kept(string input, string expected) =>
        HtmlText.ToPlainText(input).Should().Be(expected);

    [Theory]
    [InlineData("<p>Hola<o:p></o:p></p><?xml:namespace prefix = o ns = \"urn:schemas-microsoft-com:office:office\" />", "Hola")]
    [InlineData("<p>Video<iframe src=\"https://x.test\"></iframe> and line<wbr>break<input type=\"text\"></p>", "Video and linebreak")]
    public void SRC_005_word_and_unlisted_tags_are_removed(string input, string expected) =>
        HtmlText.ToPlainText(input).Should().Be(expected);

    [Fact]
    public void SRC_005_double_escaped_spaces_are_collapsed()
    {
        HtmlText.ToPlainText("<p>Literal &amp;nbsp; and AT&amp;amp;T</p>").Should().Be("Literal and AT&T");
    }

    [Fact]
    public void SRC_005_unclosed_script_mention_in_html_keeps_the_rest()
    {
        HtmlText.ToPlainText("<p>We prevent <script> attacks</p><p>Benefits: remote</p>")
            .Should().Be("We prevent <script> attacks\n\nBenefits: remote");
    }

    [Fact]
    public void SRC_005_closed_script_is_still_removed()
    {
        HtmlText.ToPlainText("<p>Hi</p><script>alert(1)</script><p>Bye</p>").Should().Be("Hi\n\nBye");
    }

    [Fact]
    public void SRC_005_rare_and_custom_tags_are_removed()
    {
        HtmlText.ToPlainText("<p>Tel <nobr>+57</nobr> <custom-el>x</custom-el> <acronym>API</acronym></p>").Should().Be("Tel +57 x API");
    }

    [Fact]
    public void SRC_005_custom_element_mentions_without_closing_are_kept()
    {
        HtmlText.ToPlainText("<p>Experience with <ng-template> and <router-outlet> in Angular</p>")
            .Should().Be("Experience with <ng-template> and <router-outlet> in Angular");
    }

    [Fact]
    public void SRC_005_unclosed_script_mention_before_real_script_keeps_the_rest()
    {
        HtmlText.ToPlainText("<p>We prevent <script> attacks</p><p>Benefits: remote</p><script>alert(1)</script><p>Bye</p>")
            .Should().Be("We prevent <script> attacks\n\nBenefits: remote\n\nBye");
    }

    [Fact]
    public void SRC_005_double_escaped_entities_inside_html_are_decoded()
    {
        HtmlText.ToPlainText("<p>a &amp;lt;b&amp;gt; c &amp;amp; d</p>").Should().Be("a <b> c & d");
    }

    [Fact]
    public void SRC_005_angle_brackets_inside_html_are_kept_as_text()
    {
        HtmlText.ToPlainText("<p>Use <b>C#</b> with List<string> and a<b</p>").Should().Be("Use C# with List<string> and a<b");
    }

    [Fact]
    public void SRC_005_table_cells_are_separated()
    {
        HtmlText.ToPlainText("<table><tr><th>Salary</th><td>5000</td></tr></table>").Should().Be("Salary 5000");
    }

    [Fact]
    public void SRC_005_double_escaped_html_is_converted()
    {
        const string escaped = "&lt;p&gt;Hello &amp;amp; bye&lt;/p&gt;&lt;ul&gt;&lt;li&gt;One&lt;/li&gt;&lt;/ul&gt;";

        HtmlText.ToPlainText(escaped).Should().Be("Hello & bye\n\n- One");
    }
}
