# Adder

Additive scene management for Unity. Group scenes into **Scene Sets**, load, unload and switch them with reference
counting so shared scenes never reload, stream the world around the player with distance zones, and keep memory low:
unloads run before loads with one asset cleanup in between.

```csharp
using Nekuzaky.Adder;

yield return Adder.Load(forest);
Adder.Switch(forest, cave);   // only the scenes that differ move
```

Documentation: [Documentation~/index.md](Documentation~/index.md). Source, issues and releases:
<https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes>.
