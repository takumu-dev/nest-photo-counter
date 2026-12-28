# Semantic versions

The app uses [semantic versions](https://semver.org) with the form `X.Y.Z`. The full repository has
one version, in `Directory.Build.props`. The first release is `v0.1.0`.

A breaking change is a change that can stop something that a user has. The public interface is the
list in [section 8.5 of the specification](../specs/photo-counter-v1.md#85-public-interface): the
rule that selects the check photos, the files that people exchange, the columns and fixed words of
the CSV file, and the database. The C# code is not a public interface, because the app is not a
library.

| Change                           | Before 1.0 | From 1.0 |
| -------------------------------- | ---------- | -------- |
| Breaking change                  | `Y`        | `X`      |
| New function that breaks nothing | `Y`        | `Y`      |
| Correction that breaks nothing   | `Z`        | `Z`      |

The app reads all older formats since version 0.1.0, also after a breaking change.

The version stays below 1.0 until the public interface does not change in real use. We did not
choose versions by date, because they do not show if an update can break something.
