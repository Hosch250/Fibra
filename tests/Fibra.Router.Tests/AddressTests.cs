namespace RouterTests;

public class AddressTests
{
    [Theory]
    [InlineData("/", new string[0])]
    [InlineData("/orders/5", new[] { "orders", "5" })]
    [InlineData("/orders/5/", new[] { "orders", "5" })]
    [InlineData("/caf%C3%A9/a%2Fb", new[] { "café", "a/b" })]
    public void Segments(string address, string[] expected) => Assert.Equal(expected, Address.Parse(address).Segments);

    /// <summary>A browser would take these for the address of another site.</summary>
    [Theory]
    [InlineData("//example.com/a?b=1")]
    [InlineData("///example.com/a?b=1")]
    [InlineData("/\\example.com/a?b=1")]
    [InlineData("\\\\example.com/a?b=1")]
    [InlineData("/\t/example.com/a?b=1")]
    [InlineData("\n//example.com/a?b=1")]
    public void Starts_with_one_slash(string address)
    {
        Assert.Equal("/example.com/a?b=1", Address.Parse(address));
        Assert.Equal("/example.com/a?b=2", Address.Parse(address).WithQuery("b", "2"));
    }

    [Theory]
    [InlineData("5", 5)]
    [InlineData("-5", -5)]
    [InlineData("0", 0)]
    [InlineData("99999999999", null)]
    [InlineData("5.0", null)]
    [InlineData("1,000", null)]
    [InlineData(" 5", null)]
    [InlineData("five", null)]
    public void Int_segments(string segment, int? expected) => Assert.Equal(expected, segment.AsInt);

    [Theory]
    [InlineData("6f9619ff-8b86-d011-b42d-00c04fc964ff", true)]
    [InlineData("6F9619FF8B86D011B42D00C04FC964FF", true)]
    [InlineData("6f9619ff", false)]
    [InlineData("5", false)]
    public void Guid_segments(string segment, bool isGuid) =>
        Assert.Equal(isGuid ? new Guid("6f9619ff-8b86-d011-b42d-00c04fc964ff") : null, segment.AsGuid);

    [Fact]
    public void Parts()
    {
        var address = Address.Parse("/orders?page=2&tag=a+b&tag=c%26d&done#my%20notes");
        Assert.Equal("/orders", address.Path);
        Assert.Equal("2", address.Query["page"]);
        Assert.Equal(["a b", "c&d"], address.Query.GetAll("tag"));
        Assert.Equal("", address.Query["done"]);
        Assert.Null(address.Query["other"]);
        Assert.Equal("my notes", address.Hash);
        Assert.Equal("/orders?page=2&tag=a%20b&tag=c%26d&done#my%20notes", address);
    }

    [Theory]
    [InlineData("/orders", "page", "2", "/orders?page=2")]
    [InlineData("/orders?page=1&sort=name#top", "page", "2", "/orders?page=2&sort=name")]
    [InlineData("/orders?tag=a&tag=b", "tag", "c", "/orders?tag=c")]
    [InlineData("/orders?page=2", "page", null, "/orders")]
    [InlineData("/orders", "q", "a&b=c", "/orders?q=a%26b%3Dc")]
    public void Query_values_can_be_changed(string address, string name, string? value, string expected) =>
        Assert.Equal(expected, Address.Parse(address).WithQuery(name, value));

    [Fact]
    public void Equal_when_the_text_is()
    {
        Assert.Equal(Address.Parse("/a?b=1"), Address.Parse("/a?b=1"));
        Assert.NotEqual(Address.Parse("/a?b=1"), Address.Parse("/a?b=2"));
    }
}
