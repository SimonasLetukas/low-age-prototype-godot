using LowAgeBalance;

namespace LowAgeCoreTests.Balance;

public class BalanceLogTests : IDisposable
{
    private static readonly DateTime Day = new(2027, 1, 15);

    private readonly string _folder = Directory.CreateTempSubdirectory("lowage-log").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void An_entry_is_a_file_named_after_its_date_and_title()
    {
        var path = new BalanceLog(_folder).Add(Day, "v1", "0123456789ab", "The Bull's push: 2 tiles!", "Because.\n", "- one\n- two\n");

        Assert.Equal("2027-01-15-the-bulls-push-2-tiles.md", Path.GetFileName(path));
        Assert.Equal("""
            # The Bull's push: 2 tiles!

            **Date:** 2027-01-15 · **Game version:** v1 · **Content:** 0123456789ab

            **Why:** Because.

            **Change:**

            - one
            - two

            """.ReplaceLineEndings("\n"), File.ReadAllText(path));
    }

    [Fact]
    public void An_entry_never_replaces_one_and_needs_a_title()
    {
        var log = new BalanceLog(_folder);
        var path = log.Add(Day, "v1", "0123456789ab", "Same", "first", "- one");

        Assert.Throws<InvalidOperationException>(() => log.Add(Day, "v1", "0123456789ab", "Same", "second", "- two"));
        Assert.Throws<InvalidOperationException>(() => log.Add(Day, "v1", "0123456789ab", "?!", "", ""));
        Assert.Contains("first", File.ReadAllText(path));
    }

    [Fact]
    public void Logged_is_what_the_content_was_after_each_entry_also_where_the_one_before_is_named()
    {
        var log = new BalanceLog(_folder);
        log.Add(Day, "v1", "0123456789ab", "One", "", "");
        File.WriteAllText(Path.Combine(_folder, "old.md"), "**Date:** 2026-12-30 · **Content:** aaaaaaaaaaaa to bbbbbbbbbbbb\n");

        Assert.Equal(["0123456789ab", "bbbbbbbbbbbb"], log.Logged.Order());
    }
}
