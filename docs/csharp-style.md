# MBG C# style

Applies to production code, tests, benchmarks, and examples. This adapts the owner's cross-project guide to MBG and .NET 11. `MBG.Core` is the visual reference. Explicit owner instructions take precedence; preserve semantic groups rather than imposing an alphabetical or accessibility sort.

## Layout

- Four spaces, block-scoped namespaces, Allman braces. Indent namespace contents too.
- One file-level `using` block, normally ordered by namespace name, followed by one blank line. Avoid redundant implicit imports.
- Namespace names follow the project and directory hierarchy. Filenames normally match the main type; related helper types may share a file.
- No padding just inside braces, trailing whitespace, column alignment, or repeated empty lines. Separate logical phases with one blank line.
- Keep auto-properties and empty hooks on one line. Simple projections and forwarding methods use `=>`.
- Strongly prefer single-line declarations, calls, parameter lists, constraints, and short expressions. There is no fixed line-length limit. Wrap only when useful, using as few continuation lines as practical.
- When wrapping an expression, leave the operator on the preceding line, including `=>`, `?`, `:`, `??`, `&&`, `or`, and `and`. Indent continuations one level, without a staircase. Keep unary operators with their operands.
- Preserve encoding and line endings. Never format generated output.

## Member order and spacing

Use role first and accessibility second:

1. Nested support types.
2. Events.
3. Public properties, indexers, and readonly data.
4. Protected/internal context accessors.
5. Configuration and dependencies.
6. Caches, collections, and mutable state.
7. Constructors.
8. API and lifecycle methods.
9. Extension hooks, handlers, and private implementation.

- Computed properties normally precede auto-properties within their semantic group.
- Keep private computed accessors near their backing state. There is no universal static/readonly/constant ordering.
- Keep related operations together; a helper can stay with its workflow when that improves readability.
- Lifecycle pairs, overloads, forwarding methods, and small semantic families can be adjacent without blank lines. Separate unrelated custom methods and families by one blank line.
- Within a method, separate guards, gathering data, calculation, state changes, and notification where those phases are substantial. Do not separate every assignment.
- Keep existing useful regions, especially in Core. Add regions sparingly for substantial groups, never as a template for every class.

## Names and visibility

- Types, methods, properties, events, and public data fields use `PascalCase`; interfaces use `I` plus a descriptive name.
- Private instance/static fields use `_camelCase`; parameters and locals use `camelCase`. No `s_`, `m_`, or ordinary `this.` qualification.
- Boolean state uses `Is...`, `Has...`, `Can...`, or a contextual state name. Methods use verbs; fallible bool-returning operations use `Try...`.
- Events describe facts or actions (`Changed`, `Started`, `Completed`); handlers use `On...` and publishing helpers use `Raise...`.
- Use descriptive state/API names. Local `ctx`, indices, axes, and mathematical abbreviations are fine. Use `_`/`__` for unused callback parameters and `_ = ...` for intentional result discard.
- State accessibility explicitly on concrete declarations, except explicit interface implementations. Interface members omit redundant `public`. Keep implementation visibility narrow and preserve deliberate extension points.
- Async methods use the `Async` suffix. Role suffixes such as `Controller`, `Context`, and `Config` must describe a real role.

## Construction and expressions

```csharp
StringBuilder text = new(256);
List<string> names = [];
List<int> pending = [with(capacity: 8)];
int[] snapshot = [.. source];
var elapsed = clock.Elapsed;
```

- For ordinary objects, put the type on the declaration and use target-typed `new(...)`, including assignments, returns, and unambiguous arguments.
- `var` remains suitable for method/property results, casts, calculations, and iteration. Sized arrays and generic `new T()` are valid exceptions to target-typed construction.
- Use collection expressions, spreads, and supported constructor arguments (`[with(capacity: count)]`) instead of equivalent collection constructors or materialization calls.
- Preserve concrete types, comparers, capacity, ordering, duplicate handling, and snapshot timing. Keep specialized APIs when no equivalent expression exists. Sized zero-filled arrays stay `new T[count]`.
- Use supported stable syntax where it directly expresses the operation: `default`, `??=`, `is not`, property patterns, switch expressions, `[^1]`, ranges, and `field` for trivial backing storage when appropriate.
- Keep explicit construction when target typing would erase the intended concrete type or prevent generic inference. Do not force syntax at the expense of clarity or behavior.

## Properties and data

- Behavior classes expose state through properties rather than public mutable fields. Owned state uses `{ get; private set; }`, constructor-assigned data `{ get; }`, and projections `=>`.
- Simple forwarding accessors use `get => ...;` / `set => ...;`; expand only accessors with real logic.
- Prefer read-only collection interfaces for inspection APIs; they do not themselves guarantee immutability.
- Small immutable results may use readonly structs with PascalCase readonly fields or getter-only properties. Records are optional.
- ECS component fields and native/interoperability layouts are intentional data shapes; preserve their layout and mutation semantics.
- Small enums can fit on one line. Larger enums use one value per line. Do not infer flags or change numeric representation for style.

## Control flow

- Prefer guards and early exits. Short single-statement conditions normally omit braces and can stay on one line. Multi-statement branches use Allman blocks.
- Keep `else` on a new line after a closing brace. Prefer a ternary for simple value selection.
- Use expression bodies for simple getters, setters, forwarding, single assignments, and straightforward callbacks; not every one-statement method must be converted.
- Related mathematical locals may share a declaration. Unrelated declarations stay separate.
- Use `for (int i = 0; i < count; i++)` for indexed traversal, `foreach (var item in items)` otherwise. State-independent helpers may be static; noncapturing predicates can use static lambdas.

## Attributes, lifecycle, and events

- Field/property attributes normally share the declaration line. Type and method attributes normally precede the declaration; tiny helper types may be compact.
- Prefer constructor injection for required dependencies. Deferred initialization must reflect an actual lifecycle.
- Prefer `event Action` / `Action<T...>` for new notifications, with nullable annotations for optional subscribers. Respect framework contracts and existing event order.
- Subscribe/unsubscribe symmetrically. Keep lifecycle pairs compact and preserve repeated-call safeguards and disposal ownership.
- Previous/current event values put the previous value first. A short payload comment is enough when needed.

## Failure paths, numbers, and documentation

- Both equality and pattern null checks are valid; preserve overloaded equality semantics. Do not add null suppression to hide initialization problems.
- `Try...` operations return normally for expected failures and set failure outputs to `default`/`null`, with accurate nullable contracts.
- Validate arguments with framework helpers and `nameof` where suitable. Preserve established throw/return contracts.
- Preserve units, precision, checked arithmetic, and fixed-point behavior. Integral float literals need not carry `f`; fractional float literals do. Short unit comments and scientific notation are welcome when useful.
- Comments and documentation are in English and sparse. Explain non-obvious intent, units, ownership, or lifetime constraints briefly; do not narrate assignments.
- XML documentation is for unclear API contracts, not every member. Keep substantial subsystem documentation in `docs` and update it when its contract changes.

Update this guide when the owner establishes a new preference. It does not impose an async/cancellation policy, record policy, test naming template, or new architecture.
