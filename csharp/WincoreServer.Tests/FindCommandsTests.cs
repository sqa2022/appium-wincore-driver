using System.Text.Json;
using WincoreServer.Commands;
using WincoreServer.State;
using WincoreServer.Uia3;
using Xunit;

namespace WincoreServer.Tests;

public class FindCommandsTests
{
    private readonly SessionState _state = new();
    private readonly FakeElement _context = Element(1);

    public FindCommandsTests()
    {
        _context.Fake.Members["get_CurrentNativeWindowHandle"] = _ => IntPtr.Zero;
        _context.Fake.Members["get_CurrentName"] = _ => "NumberPad";
        _state.SaveElementAndReturnId(_context.Element);
    }

    private static FakeElement Element(int id)
    {
        var element = new FakeElement();
        element.Fake.Members["GetRuntimeId"] = _ => new[] { 42, id };
        return element;
    }

    private static IUIAutomationElementArray Matches(params FakeElement[] elements)
    {
        var (array, fake) = UiaFake.Create<IUIAutomationElementArray>();
        fake.Members["get_Length"] = _ => elements.Length;
        fake.Members["GetElement"] = args => elements[(int)args![0]!].Element;
        return array;
    }

    // Let the server build a real UIA condition from the wire format. Only the
    // search and its results are faked, so this needs no running application.
    private static JsonElement Query(string scope) => JsonSerializer.SerializeToElement(new
    {
        contextElementId = "42.1",
        scope,
        condition = new
        {
            type = "and",
            conditions = new object[]
            {
                new { type = "property", property = "IsEnabled", value = true },
                new { type = "not", condition = new { type = "property", property = "ControlType", value = "Edit" } },
            },
        },
    });

    [Theory]
    [InlineData("element", TreeScope.Element)]
    [InlineData("children", TreeScope.Children)]
    [InlineData("child-or-self", TreeScope.Element | TreeScope.Children)]
    [InlineData("descendants", TreeScope.Descendants)]
    [InlineData("subtree", TreeScope.Subtree)]
    public void FindElement_SearchesTheContextAndRegistersTheMatch(string scope, TreeScope expected)
    {
        var match = expected == TreeScope.Element ? _context : Element(2);
        _context.Fake.Members["FindFirst"] = args =>
        {
            Assert.Equal(expected, args![0]);
            Assert.NotNull(args[1]);
            return match.Element;
        };

        var id = Assert.IsType<string>(FindCommands.FindElement(_state, Query(scope)));
        Assert.Same(match.Element, _state.GetElement(id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FindElement_SubtreeRetriesSelfWhenTheProviderReturnsNoMatch(bool matchesSelf)
    {
        var scopes = new List<TreeScope>();
        _context.Fake.Members["FindFirst"] = args =>
        {
            var scope = (TreeScope)args![0]!;
            scopes.Add(scope);
            return scope == TreeScope.Element && matchesSelf ? _context.Element : null;
        };

        Assert.Equal(matchesSelf ? "42.1" : null, FindCommands.FindElement(_state, Query("subtree")));
        Assert.Equal(new[] { TreeScope.Subtree, TreeScope.Element }, scopes);
    }

    [Fact]
    public void FindElements_ReturnsAnEmptyArrayWhenNeitherButtonMatches()
    {
        _context.Fake.Members["FindAll"] = args =>
        {
            Assert.Equal(TreeScope.Children, args![0]);
            Assert.NotNull(args[1]);
            return Matches();
        };
        var query = JsonSerializer.SerializeToElement(new
        {
            contextElementId = "42.1",
            scope = "children",
            condition = new
            {
                type = "or",
                conditions = new[]
                {
                    new { type = "property", property = "AutomationId", value = "num1Button" },
                    new { type = "property", property = "AutomationId", value = "num2Button" },
                },
            },
        });

        Assert.Empty(Assert.IsType<string[]>(FindCommands.FindElements(_state, query)));
    }

    [Fact]
    public void FindElements_SkipsVanishedDescendantsWithoutReorderingSurvivors()
    {
        var vanished = new FakeElement();
        vanished.Fake.Members["GetRuntimeId"] = _ => throw FakeElement.ElementNotAvailable();
        _context.Fake.Members["FindAll"] = args =>
        {
            Assert.Equal(TreeScope.Descendants, args![0]);
            return Matches(Element(3), vanished, Element(2));
        };

        var ids = Assert.IsType<string[]>(FindCommands.FindElements(_state, Query("descendants")));
        Assert.Equal(new[] { "42.3", "42.2" }, ids);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FindElements_SubtreeIncludesMatchingSelfOnceAndFirst(bool providerIncludesSelf)
    {
        var child = Element(2);
        _context.Fake.Members["FindAll"] = args =>
        {
            Assert.Equal(TreeScope.Subtree, args![0]);
            return providerIncludesSelf ? Matches(_context, child) : Matches(child);
        };
        _context.Fake.Members["FindFirst"] = args =>
        {
            Assert.Equal(TreeScope.Element, args![0]);
            return _context.Element;
        };

        var ids = Assert.IsType<string[]>(FindCommands.FindElements(_state, Query("subtree")));
        Assert.Equal(new[] { "42.1", "42.2" }, ids);
    }
}
