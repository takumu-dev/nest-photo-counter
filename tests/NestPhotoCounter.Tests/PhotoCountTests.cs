using NestPhotoCounter.Core;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>The rules of the species lines, without a disk and a screen.</summary>
public sealed class PhotoCountTests
{
    private static readonly Species _stork = new(Guid.NewGuid(), "White stork", '1');
    private static readonly Species _swan = new(Guid.NewGuid(), "Mute swan", '2');

    [Fact]
    public void A_new_line_has_three_empty_boxes()
    {
        PhotoCount count = PhotoCount.Empty.AddLine(_stork);

        Assert.Equal([new SpeciesLine(_stork, null, null, null)], count.Lines);
    }

    [Fact]
    public void A_species_has_one_line_only_and_a_new_line_comes_last()
    {
        PhotoCount count = PhotoCount.Empty.AddLine(_stork).AddLine(_swan).AddOne(_stork, CountBox.Adults);

        PhotoCount again = count.AddLine(_stork);

        Assert.Same(count, again);
        Assert.Equal([new SpeciesLine(_stork, 1), new SpeciesLine(_swan)], again.Lines);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(9998, 9999)]
    [InlineData(9999, 9999)]
    public void Adding_one_makes_an_empty_box_1_and_stops_at_9999(int? before, int after) =>
        AssertChange(before, after, (count, box) => count.AddOne(_stork, box));

    [Theory]
    [InlineData(null, null)]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(5, 4)]
    public void Removing_one_keeps_an_empty_box_empty_and_stops_at_0(int? before, int? after) =>
        AssertChange(before, after, (count, box) => count.RemoveOne(_stork, box));

    [Theory]
    [InlineData(-1)]
    [InlineData(10_000)]
    public void A_box_refuses_a_number_that_is_not_from_0_to_9999(int number)
    {
        PhotoCount count = PhotoCount.Empty.AddLine(_stork);

        Assert.Throws<ArgumentOutOfRangeException>(() => count.SetNumber(_stork, CountBox.Eggs, number));
    }

    [Fact]
    public void Removing_a_line_keeps_the_other_lines()
    {
        PhotoCount count = PhotoCount.Empty.AddLine(_stork).AddLine(_swan).AddOne(_swan, CountBox.Eggs);

        Assert.Equal([new SpeciesLine(_swan, Eggs: 1)], count.RemoveLine(_stork).Lines);
    }

    [Fact]
    public void An_action_for_a_species_without_a_line_has_no_effect()
    {
        PhotoCount count = PhotoCount.Empty.AddLine(_stork);

        Assert.Same(count, count.AddOne(_swan, CountBox.Adults));
        Assert.Same(count, count.RemoveLine(_swan));
    }

    [Fact]
    public void A_photo_is_finished_only_when_each_line_has_a_number()
    {
        PhotoCount empty = PhotoCount.Empty;
        PhotoCount one = empty.AddLine(_stork);
        // A 0 is a number: the user looked and saw none.
        PhotoCount counted = one.SetNumber(_stork, CountBox.Eggs, 0);

        Assert.Equal(PhotoState.NotCounted, empty.State);
        Assert.Equal(PhotoState.NotCounted, one.State);
        Assert.Equal(PhotoState.Counted, counted.State);
        Assert.Equal(PhotoState.NotCounted, counted.AddLine(_swan).State);
        Assert.Equal([_swan], counted.AddLine(_swan).EmptyLines);
        Assert.Equal(PhotoState.NotCounted, empty.WithNote("Only a note").State);
    }

    [Theory]
    [InlineData(PhotoState.NoBirds)]
    [InlineData(PhotoState.NotClear)]
    public void No_birds_and_not_clear_have_no_lines_and_keep_the_note(PhotoState state)
    {
        PhotoCount count = PhotoCount.Empty.AddLine(_stork).AddOne(_stork, CountBox.Adults).WithNote("Fog");

        PhotoCount marked = count.Mark(state);

        Assert.Equal(state, marked.State);
        Assert.Empty(marked.Lines);
        Assert.Equal("Fog", marked.Note);
        Assert.Same(marked, marked.Mark(state));
    }

    [Theory]
    [InlineData(PhotoState.NotCounted)]
    [InlineData(PhotoState.Counted)]
    public void Only_the_lines_decide_if_a_photo_is_counted(PhotoState state) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PhotoCount.Empty.Mark(state));

    [Fact]
    public void A_new_line_ends_no_birds_and_keeps_the_note()
    {
        PhotoCount count = PhotoCount.Empty.Mark(PhotoState.NoBirds).WithNote("Wind").AddLine(_stork);

        Assert.Equal(PhotoState.NotCounted, count.State);
        Assert.Equal("Wind", count.Note);
        Assert.Equal(PhotoState.Counted, count.AddOne(_stork, CountBox.Adults).State);
    }

    [Fact]
    public void Each_change_of_a_line_keeps_the_note()
    {
        PhotoCount count = PhotoCount.Empty.WithNote("Ring").AddLine(_stork).AddLine(_swan);

        Assert.Equal("Ring", count.AddOne(_stork, CountBox.Adults).RemoveLine(_swan).Note);
    }

    [Fact]
    public void A_copy_has_the_species_in_the_same_order_with_empty_boxes()
    {
        PhotoCount before = PhotoCount.Empty.AddLine(_swan).AddLine(_stork)
            .SetNumber(_swan, CountBox.Adults, 2).SetNumber(_stork, CountBox.Eggs, 0)
            .WithNote("Not for the next photo");

        PhotoCount copy = PhotoCount.Empty.WithNote("Mine").CopySpecies(before);

        Assert.Equal([new SpeciesLine(_swan), new SpeciesLine(_stork)], copy.Lines);
        Assert.Equal("Mine", copy.Note);
        Assert.Equal(PhotoState.NotCounted, copy.State);
    }

    [Fact]
    public void A_copy_never_changes_a_photo_that_has_lines()
    {
        PhotoCount before = PhotoCount.Empty.AddLine(_stork);
        PhotoCount count = PhotoCount.Empty.AddLine(_swan);

        Assert.Same(count, count.CopySpecies(before));
        // The photo before has nothing to copy, so "No birds" stays.
        PhotoCount marked = PhotoCount.Empty.Mark(PhotoState.NoBirds);
        Assert.Same(marked, marked.CopySpecies(PhotoCount.Empty));
    }

    [Fact]
    public void A_note_has_500_characters_or_fewer()
    {
        string longest = new('æ', 500);

        PhotoCount count = PhotoCount.Empty.WithNote(longest);

        Assert.Equal(longest, count.Note);
        Assert.Same(count, count.WithNote(longest));
        Assert.Throws<ArgumentOutOfRangeException>(() => count.WithNote(longest + "x"));
    }

    // Each box changes alone. The two others have other values, so that a mix of the boxes is visible.
    private static void AssertChange(int? before, int? after, Func<PhotoCount, CountBox, PhotoCount> change)
    {
        foreach (CountBox box in Enum.GetValues<CountBox>())
        {
            PhotoCount start = PhotoCount.Empty.AddLine(_swan).AddLine(_stork);
            foreach (CountBox other in Enum.GetValues<CountBox>())
            {
                start = start.SetNumber(_stork, other, 100 + (int)other);
            }

            start = start.SetNumber(_stork, box, before);
            PhotoCount changed = change(start, box);

            Assert.Equal(2, changed.Lines.Count);
            Assert.Equal(new SpeciesLine(_swan), changed.Lines[0]);
            foreach (CountBox other in Enum.GetValues<CountBox>())
            {
                Assert.Equal(other == box ? after : 100 + (int)other, changed.Lines[1][other]);
            }

            // The app does not save a change without an effect.
            Assert.Equal(before == after, ReferenceEquals(start, changed));
        }
    }
}
