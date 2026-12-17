# Homesteader translations

English text for **items, buildings, recipes, research, plants, incidents, thoughts, backstories, and scenarios** is in `Homesteader/Defs/` (including `Defs/BackstoryDefs/` and `Defs/ScenarioDefs/`).

C# strings (wash tub rejection, passive cooler inspect, Tastes tab, Kats Effect letter body) are in `Languages/English/Keyed/Homesteader.xml`.

**Shipped:** `ChineseSimplified` and `Russian` include Keyed + full DefInjected packs.

## Add a language (example: Russian)

```
Homesteader/
  Languages/
    Russian/
      Keyed/
        Homesteader.xml
      DefInjected/
        ThingDef/
          Buildings_Homestead.xml
          Items_Food.xml
        RecipeDef/
          Recipes_Farmstead.xml
        ResearchProjectDef/
          …
        ThoughtDef/
          Thoughts_Homestead.xml
```

### Keyed

Copy `English/Keyed/Homesteader.xml`, translate values, keep tag names and `{0}` placeholders.

### DefInjected

Override def fields by `defName`:

```xml
<Homesteader_RootCellar.label>корневая погреб</Homesteader_RootCellar.label>
<Homesteader_RootCellar.description>…</Homesteader_RootCellar.description>
```

Thoughts, hediffs, and incidents use the same pattern (`Homesteader_KatsDirective.label`, etc.).

Package id: `AzraelGodKing.Homesteader`
