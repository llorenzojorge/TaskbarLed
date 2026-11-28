using TaskbarLed.Core.Updates;

namespace TaskbarLed.Core.Tests;

public class UpdateCheckTests
{
    private static string Release(string tag, bool draft = false, bool prerelease = false) =>
        $$"""{"tag_name":"{{tag}}","draft":{{(draft ? "true" : "false")}},"prerelease":{{(prerelease ? "true" : "false")}},"html_url":"https://example.invalid/elsewhere"}""";

    [Fact]
    public void A_newer_release_is_reported()
    {
        Assert.Equal(new Version(1, 5, 0), UpdateCheck.NewerRelease("1.4.0+77b0f29", Release("v1.5.0")));
    }

    [Theory]
    [InlineData("1.5.0")]
    [InlineData("1.6.2+abc")]
    public void The_same_or_an_older_release_is_not_reported(string current)
    {
        Assert.Null(UpdateCheck.NewerRelease(current, Release("v1.5.0")));
    }

    [Fact]
    public void Versions_compare_as_numbers_not_text()
    {
        Assert.Equal(new Version(1, 10, 0), UpdateCheck.NewerRelease("1.9.3", Release("v1.10.0")));
    }

    [Fact]
    public void A_development_build_never_asks_to_update()
    {
        Assert.Null(UpdateCheck.NewerRelease("0.0.0-dev+77b0f29", Release("v9.0.0")));
        Assert.Null(UpdateCheck.NewerRelease(null, Release("v9.0.0")));
    }

    [Fact]
    public void Drafts_and_pre_releases_are_ignored()
    {
        Assert.Null(UpdateCheck.NewerRelease("1.4.0", Release("v1.5.0", draft: true)));
        Assert.Null(UpdateCheck.NewerRelease("1.4.0", Release("v1.5.0", prerelease: true)));
        Assert.Null(UpdateCheck.NewerRelease("1.4.0", Release("v1.5.0-beta")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"tag_name":150}""")]
    [InlineData("""{"message":"API rate limit exceeded"}""")]
    [InlineData("""{"tag_name":"v1.5"}""")]
    [InlineData("""{"tag_name":"v1.5.0.1"}""")]
    [InlineData("""{"tag_name":"v1.-5.0"}""")]
    [InlineData("""{"tag_name":"v99999999.0.0"}""")]
    public void An_unusable_response_is_ignored_without_throwing(string json)
    {
        Assert.Null(UpdateCheck.NewerRelease("1.4.0", json));
    }

    [Fact]
    public void The_link_is_always_our_release_page_never_one_from_the_response()
    {
        Assert.Equal("https://github.com/llorenzojorge/TaskbarLed/releases/latest", UpdateCheck.ReleasesPage.AbsoluteUri);
    }

    [Fact]
    public void The_label_reads_like_the_tag()
    {
        Assert.Equal("v1.5.0", UpdateCheck.Label(new Version(1, 5, 0)));
    }
}
