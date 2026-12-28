using UMBFY.Umbraco.PropertyRules.Domain.Rules;

namespace UMBFY.Umbraco.PropertyRules.Evaluation;

/// <summary>
/// Maps source properties to the rules that depend on them, so a property change triggers
/// only the affected rules instead of a full re-evaluation.
/// <para>
/// Also detects circular dependencies: a rule whose target feeds another rule's source,
/// transitively back to its own source. A cycle is not rejected outright — the engine
/// still evaluates once, in priority order, and never loops — but it is reported so the
/// administrator can see why a rule's effect looks unstable.
/// </para>
/// </summary>
public sealed class RuleDependencyGraph
{
    private readonly Dictionary<Guid, List<PropertyRule>> _rulesBySource;
    private readonly Dictionary<Guid, HashSet<Guid>> _propertyEdges;

    private RuleDependencyGraph(
        Dictionary<Guid, List<PropertyRule>> rulesBySource,
        Dictionary<Guid, HashSet<Guid>> propertyEdges,
        IReadOnlyList<PropertyRule> rules)
    {
        _rulesBySource = rulesBySource;
        _propertyEdges = propertyEdges;
        Rules = rules;
    }

    /// <summary>Every rule in the graph, in priority order.</summary>
    public IReadOnlyList<PropertyRule> Rules { get; }

    /// <summary>Builds a graph for one content type's rules.</summary>
    public static RuleDependencyGraph Build(IEnumerable<PropertyRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        PropertyRule[] ordered = rules
            .OrderBy(rule => rule.Priority)
            .ThenBy(rule => rule.Id)
            .ToArray();

        var bySource = new Dictionary<Guid, List<PropertyRule>>();
        var edges = new Dictionary<Guid, HashSet<Guid>>();

        foreach (PropertyRule rule in ordered)
        {
            Guid[] sources = rule.Condition
                .Flatten()
                .Select(condition => condition.Source.PropertyKey)
                .Distinct()
                .ToArray();

            Guid[] targets = rule.Targets
                .Select(target => target.Property.PropertyKey)
                .Distinct()
                .ToArray();

            foreach (Guid source in sources)
            {
                if (!bySource.TryGetValue(source, out List<PropertyRule>? list))
                {
                    list = [];
                    bySource[source] = list;
                }

                list.Add(rule);

                if (!edges.TryGetValue(source, out HashSet<Guid>? outgoing))
                {
                    outgoing = [];
                    edges[source] = outgoing;
                }

                foreach (Guid target in targets)
                {
                    outgoing.Add(target);
                }
            }
        }

        return new RuleDependencyGraph(bySource, edges, ordered);
    }

    /// <summary>
    /// Rules that must be re-evaluated because one of their source properties changed.
    /// Returns an empty list when nothing depends on the property.
    /// </summary>
    public IReadOnlyList<PropertyRule> RulesDependingOn(Guid propertyKey) =>
        _rulesBySource.TryGetValue(propertyKey, out List<PropertyRule>? rules)
            ? rules
            : Array.Empty<PropertyRule>();

    /// <summary>Every source property any rule in this graph observes.</summary>
    public IReadOnlyCollection<Guid> ObservedProperties => _rulesBySource.Keys;

    /// <summary>
    /// Property keys that take part in a dependency cycle, found with an iterative
    /// depth-first search. Iterative rather than recursive so a deeply chained schema
    /// cannot overflow the stack.
    /// </summary>
    public IReadOnlyList<Guid> FindCycles()
    {
        var cyclic = new HashSet<Guid>();
        var state = new Dictionary<Guid, int>(); // 0 unvisited, 1 on stack, 2 done

        foreach (Guid start in _propertyEdges.Keys)
        {
            if (state.GetValueOrDefault(start) != 0)
            {
                continue;
            }

            var stack = new Stack<(Guid Node, IEnumerator<Guid> Children)>();
            state[start] = 1;
            stack.Push((start, Children(start)));

            while (stack.Count > 0)
            {
                (Guid node, IEnumerator<Guid> children) = stack.Peek();

                if (children.MoveNext())
                {
                    Guid child = children.Current;
                    int childState = state.GetValueOrDefault(child);

                    if (childState == 1)
                    {
                        // Back edge: everything currently on the stack is in the cycle.
                        cyclic.Add(child);
                        foreach ((Guid onStack, _) in stack)
                        {
                            cyclic.Add(onStack);
                        }
                    }
                    else if (childState == 0)
                    {
                        state[child] = 1;
                        stack.Push((child, Children(child)));
                    }
                }
                else
                {
                    state[node] = 2;
                    children.Dispose();
                    stack.Pop();
                }
            }
        }

        return cyclic.OrderBy(key => key).ToArray();
    }

    private IEnumerator<Guid> Children(Guid node) =>
        (_propertyEdges.TryGetValue(node, out HashSet<Guid>? children)
            ? children.OrderBy(key => key)
            : Enumerable.Empty<Guid>())
        .GetEnumerator();
}
