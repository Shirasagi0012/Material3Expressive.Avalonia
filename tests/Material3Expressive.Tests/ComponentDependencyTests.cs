using Material3Expressive.Components;
using Mono.Cecil;
using Xunit;

namespace Material3Expressive.Tests;

public class ComponentDependencyTests
{
    [Fact]
    public void CompiledComponentsAreAcyclicAndFoundationDoesNotCallComponents()
    {
        // The public namespace is intentionally shared. Recover the actual owner from
        // portable PDBs, including methods moved into nested async/closure types.
        using var library = ModuleDefinition.ReadModule(typeof(MaterialSurface).Assembly.Location,
            new ReaderParameters { ReadSymbols = true });
        var types = library.GetTypes().Where(t => t.FullName.StartsWith("Material3Expressive.")).ToArray();
        var owners = types.SelectMany(type => type.Methods.SelectMany(method => method.DebugInformation.SequencePoints)
                .Select(point => (Type: Outer(type), Path: point.Document.Url.Replace('\\', '/'))))
            .Select(row => (row.Type, Owner: Module(row.Path)))
            .Where(row => row.Owner is not null)
            .Distinct().ToDictionary(row => row.Type, row => row.Owner!);
        // Fail loudly if the build no longer supplies source paths.
        Assert.Equal("Surface", owners[typeof(MaterialSurface).FullName!]);
        Assert.Contains("Foundation", owners.Values);

        var graph = owners.Values.Distinct().ToDictionary(name => name, _ => new Dictionary<string, string>());
        foreach (var type in types)
        {
            var source = Outer(type);
            if (!owners.TryGetValue(source, out var from)) continue;
            void Reference(TypeReference? target)
            {
                if (target is null || target.IsGenericParameter) return;
                if (target is GenericInstanceType generic)
                    foreach (var argument in generic.GenericArguments) Reference(argument);
                var name = Outer(target.GetElementType());
                if (owners.TryGetValue(name, out var to) && from != to)
                    graph[from].TryAdd(to, $"{source} -> {name}");
            }

            Reference(type.BaseType);
            foreach (var item in type.Interfaces) Reference(item.InterfaceType);
            foreach (var field in type.Fields) Reference(field.FieldType);
            foreach (var method in type.Methods)
            {
                Reference(method.ReturnType);
                foreach (var p in method.Parameters) Reference(p.ParameterType);
                if (!method.HasBody) continue;
                foreach (var v in method.Body.Variables) Reference(v.VariableType);
                foreach (var instruction in method.Body.Instructions)
                {
                    if (instruction.Operand is TypeReference target) Reference(target);
                    else if (instruction.Operand is MemberReference member) Reference(member.DeclaringType);
                    if (instruction.Operand is GenericInstanceMethod call)
                        foreach (var argument in call.GenericArguments) Reference(argument);
                }
            }
        }

        Assert.Empty(graph["Foundation"].Values);
        var done = new HashSet<string>();
        var path = new List<string>();
        foreach (var name in graph.Keys) Visit(name);

        void Visit(string name)
        {
            if (done.Contains(name)) return;
            var start = path.IndexOf(name);
            if (start >= 0)
            {
                var cycle = path.Skip(start).Append(name).ToArray();
                Assert.Fail(string.Join(" -> ", cycle) + Environment.NewLine +
                    string.Join(Environment.NewLine, cycle.Zip(cycle.Skip(1), (a, b) => graph[a][b])));
            }
            path.Add(name);
            foreach (var next in graph[name].Keys) Visit(next);
            path.RemoveAt(path.Count - 1);
            done.Add(name);
        }

        static string Outer(TypeReference type)
        {
            while (type.DeclaringType is { } parent) type = parent;
            return type.FullName;
        }

        static string? Module(string path)
        {
            const string root = "/Material3Expressive/";
            var start = path.LastIndexOf(root, StringComparison.Ordinal);
            if (start < 0) return null;
            return path[(start + root.Length)..].Split('/') switch
            {
                ["Foundation", ..] => "Foundation",
                ["Components", var component, ..] => component,
                _ => null,
            };
        }
    }
}
