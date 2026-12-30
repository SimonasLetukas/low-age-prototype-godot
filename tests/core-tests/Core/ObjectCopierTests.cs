using System.Net;
using FluentAssertions;
using LowAgeCommon.Copying;

namespace LowAgeTests.Core;

/// <summary>
/// Copying an object with everything it refers to (<see cref="ObjectCopier"/>): what is copied, shared, left out and
/// refused.
/// </summary>
public class ObjectCopierTests
{
    private sealed class Node(string name)
    {
        public string Name { get; } = name;
        public Node? Next { get; set; }
        public List<Node> Others { get; } = [];
        public event Action<string> Told = delegate { };
        public void Tell(string what) => Told(what);
        public Func<string>? Answer { get; set; }
        public object? Anything { get; set; }
    }

    private sealed class Listener
    {
        public List<string> Heard { get; } = [];
        public void Hear(string what) => Heard.Add(what);
    }

    private sealed class Outsider
    {
        public int Heard { get; private set; }
        public void Hear(string what) => Heard++;
        public string Say() => "from outside";
    }

    /// <summary>What never changes, as the rules below say.</summary>
    private sealed record Definition(string Name);

    private sealed record ByItsParts(Node Node, int Number);

    /// <summary>Its hash, which it writes itself, is of the list it has.</summary>
    private sealed class ByItsList
    {
        public List<int> List { get; } = [1];
        public override int GetHashCode() => List.GetHashCode();
        public override bool Equals(object? other) => other is ByItsList by && by.List.Equals(List);
    }

    private sealed class MakesItsOwn : ICopiesItself
    {
        public bool IsItsOwn { get; private init; }
        public Node? Of { get; init; }

        public object CopyItself(ObjectCopier copier) => new MakesItsOwn { IsItsOwn = true, Of = copier.CopyOf(Of) };
    }

    private static readonly CopyRules Rules = new([], [typeof(Node), typeof(Listener), typeof(ByItsParts), typeof(ByItsList),
        typeof(MakesItsOwn)], [], [typeof(Definition)]);

    private static T Copy<T>(T original) where T : class => new ObjectCopier(Rules).Copy(original);

    [Fact]
    public void WhatRefersToEachOther_ShouldDoSoInTheCopy_WhichChangesOnItsOwn()
    {
        var original = new Node("one") { Next = new Node("two") };
        original.Next.Next = original;
        original.Others.AddRange([original, original.Next]);

        var copy = Copy(original);
        copy.Others.Add(new Node("three"));

        copy.Should().NotBeSameAs(original);
        copy.Name.Should().Be("one");
        copy.Next!.Should().NotBeSameAs(original.Next);
        copy.Next!.Next.Should().BeSameAs(copy);
        copy.Others.Take(2).Should().Equal(copy, copy.Next);
        original.Others.Should().HaveCount(2);
    }

    [Fact]
    public void WhatNeverChanges_ShouldBeShared_ButNotTheListsAndArraysHoldingIt()
    {
        var definition = new Definition("a stat");
        var list = new List<Definition>(8) { definition };
        Definition[] array = [definition];

        var (copiedList, copiedArray) = (Copy(list), Copy(array));
        copiedList.Add(new Definition("another"));
        copiedArray[0] = new Definition("another");

        copiedList[0].Should().BeSameAs(definition);
        list.Should().ContainSingle();
        list.Add(new Definition("a third"));
        copiedList[1].Name.Should().Be("another");
        array[0].Should().BeSameAs(definition);
    }

    [Fact]
    public void AKeyWritingItsOwnHash_ShouldBeFoundInTheCopy_WhateverTheHashIsOf()
    {
        var key = new ByItsList();

        var copy = Copy(new List<object> { key, new HashSet<ByItsList> { key } });

        ((HashSet<ByItsList>)copy[1]).Contains((ByItsList)copy[0]).Should().BeTrue();
    }

    [Fact]
    public void Values_ShouldHaveTheirReferencesCopied_AlsoInArraysAndAsObjects()
    {
        var node = new Node("one");
        node.Anything = (1, node, (2L, node.Others));

        var copy = Copy(node);
        var (number, itself, (another, others)) = ((int, Node, (long, List<Node>)))copy.Anything!;
        var array = Copy(new (int, Node)[] { (3, node), (4, node) });

        (number, another).Should().Be((1, 2L));
        itself.Should().BeSameAs(copy);
        others.Should().BeSameAs(copy.Others).And.NotBeSameAs(node.Others);
        array.Select(item => item.Item1).Should().Equal(3, 4);
        array[0].Item2.Should().BeSameAs(array[1].Item2).And.NotBeSameAs(node);
    }

    [Fact]
    public void KeysHashedAsTheObjectTheyAre_ShouldBeFoundInTheCopy_InTheSameOrder()
    {
        var nodes = Enumerable.Range(0, 50).Select(number => new Node(number.ToString())).ToList();
        var original = (nodes, nodes.ToDictionary(node => node, node => node.Name), nodes.ToHashSet(),
            nodes.ToDictionary(node => new ByItsParts(node, 1)), nodes.ToDictionary(node => (node, "tuple")));

        var (copies, byNode, set, byParts, byTuple) = ((List<Node>, Dictionary<Node, string>, HashSet<Node>,
            Dictionary<ByItsParts, Node>, Dictionary<(Node, string), Node>))Copy(new object[] { original })[0];

        foreach (var copy in copies)
        {
            byNode[copy].Should().Be(copy.Name);
            set.Contains(copy).Should().BeTrue();
            byParts[new ByItsParts(copy, 1)].Should().BeSameAs(copy);
            byTuple[(copy, "tuple")].Should().BeSameAs(copy);
        }
        byNode.Keys.Should().Equal(copies);
        set.Should().Equal(copies).And.NotIntersectWith(nodes);
    }

    [Fact]
    public void Listeners_ShouldListenToTheCopy_IfTheyAreCopied_AndBeLeftOutOtherwise()
    {
        var node = new Node("one");
        var (listener, outsider, caught) = (new Listener(), new Outsider(), new Node("caught"));
        node.Told += listener.Hear;
        node.Told += outsider.Hear;
        node.Told += what => caught.Anything = what;
        node.Anything = listener;
        node.Next = caught;

        // The lambda's own object is of this test class: only what the rules name is copied
        var rules = new CopyRules([], [typeof(Node), typeof(Listener)], [], []);
        var copy = new ObjectCopier(rules).Copy(node);
        copy.Tell("hello");

        ((Listener)copy.Anything!).Heard.Should().Equal("hello");
        listener.Heard.Should().BeEmpty();
        outsider.Heard.Should().Be(0, "it isn't copied, and doesn't listen to the copy");
        caught.Anything.Should().BeNull();
        copy.Told -= ((Listener)copy.Anything!).Hear;
        copy.Tell("again");
        ((Listener)copy.Anything!).Heard.Should().Equal(["hello"], "a copied listener can stop listening");
    }

    [Fact]
    public void AnAnswerFromOutside_ShouldBeRefused_UnlessItIsReplaced()
    {
        var node = new Node("one") { Answer = new Outsider().Say };

        var copying = () => Copy(node);
        copying.Should().Throw<NotSupportedException>().WithMessage("*Say*replacement*");

        var copier = new ObjectCopier(Rules);
        copier.Replace(node.Answer, () => "from the copy's");
        copier.Copy(node).Answer!().Should().Be("from the copy's");
        node.Answer().Should().Be("from outside");
    }

    [Fact]
    public void AnUnknownObject_ShouldBeRefused_ByName()
    {
        var copying = () => Copy(new Node("one") { Anything = new IPEndPoint(0, 0) });

        copying.Should().Throw<NotSupportedException>().WithMessage($"*{typeof(IPEndPoint).FullName}*");
    }

    [Fact]
    public void AnObjectThatCopiesItself_ShouldBeAsked_AndFitInWithTheRest()
    {
        var node = new Node("one");
        node.Anything = new MakesItsOwn { Of = node };

        var copy = Copy(node);

        ((MakesItsOwn)copy.Anything!).IsItsOwn.Should().BeTrue();
        ((MakesItsOwn)copy.Anything!).Of.Should().BeSameAs(copy);
    }

    [Fact]
    public void RandomSources_ShouldGoOnAlike_AndApart()
    {
        var random = new Random(5);
        random.Next();

        var copy = Copy(random);

        var next = Enumerable.Range(0, 20).Select(_ => copy.Next()).ToList();
        Enumerable.Range(0, 20).Select(_ => random.Next()).Should().Equal(next);
    }
}
