# Stackr

Additive scene management for Unity. Group scenes into **Scene Sets**, load, unload and switch them with reference
counting so shared scenes never reload, stream the world around the player with distance zones, and keep memory low:
unloads run before loads with one asset cleanup in between.

```csharp
using Nekuzaky.Stackr;

yield return Stackr.Load(forest);
Stackr.Switch(forest, cave);   // only the scenes that differ move
```

Documentation: [Documentation~/index.md](Documentation~/index.md), also in **Tools > Stackr > Documentation**. Support:
from Stackr's page on the Unity Asset Store.
