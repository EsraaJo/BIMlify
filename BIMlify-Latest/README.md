# BIMlify V1.0.0 transfer snapshot

This folder holds a source and package snapshot prepared for transferring BIMlify to another computer. The repository is public; keep passwords, private keys, model files and personal information out of it.

- `Packages/BIMlify-v1.0.0-Revit-2024-2027-V3.zip` contains the four Revit bundles available on 1 December 2026.
- `Source/2024` contains the existing 2024 source baseline; `Source/2025-2027` contains the newer-runtime source baseline.
- `Overrides/SheetOrganization191.cs` and `Overrides/BimQualitySuite.cs` contain the latest Smart Sheets and Smart Links source used in the recent CleanerUi builds.
- `Overrides/<year>/DashboardEnhancements.cs` is the year-specific dashboard and account source used by each build.
- `Branding/BIMlify_Original-3D.png` is the original 3D logo image. The release package contains the branding and icons included in the bundles.

## Continuing development

This is a snapshot, not a verified portable build system. The original builds used response files and Revit API references installed at paths specific to the original machine. Set up compatible Revit SDK/API references and build dependencies on the new machine, incorporate the applicable overrides, and verify builds and functionality before release. Do not assume the baseline project files alone reproduce V3.

The recent Smart Links changes enumerate project external file references, support existing Revit links and linked CAD reload, and support changing a DWG link path. Other external references are review-only. Test in Revit before distribution.

An outstanding report concerns clash image export producing an empty folder in a different project on Revit 2026. The exact failure has not been established; check the export summary/error, selected filters, dated output folder and representative host/linked clash geometry. Do not claim it is fixed without a real Revit test. The export progress overlay does not currently provide a close button; a safe cancel path would need to restore the temporary view and transaction state.

The chat history is not included in this repository. Use an account data export or a separate handover if the conversation itself is needed.
