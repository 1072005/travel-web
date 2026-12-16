using Travel.Domain.Entities;
using Xunit;
public class PlaceTests
{
    [Fact]
    public void CoverSurvivesSorting()
    {
        var p = new Place();
        for (int i = 0; i < 3; i++) p.Images.Add(new() { Id = Guid.NewGuid(), StorageKey = "test", SortOrder = 3 - i });
        p.NormalizeImages(p.Images[0].Id);
        Assert.True(p.Images[0].IsCover); Assert.Equal(2, p.Images[0].SortOrder);
        p.Images.RemoveAt(0); p.NormalizeImages(); Assert.Single(p.Images, i => i.IsCover);
    }
}
