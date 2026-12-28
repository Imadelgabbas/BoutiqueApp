#!/usr/bin/env bash
set -euo pipefail
mkdir -p reports
project=Tests/CashDelivery.Tests.csproj
dotnet restore "$project" -p:NuGetAuditMode=all -warnaserror:NU1904
dotnet build "$project" -c Release --no-restore -p:EnableNETAnalyzers=true -p:AnalysisLevel=latest-recommended -warnaserror:NU1904 | tee reports/build.log
# Le projet de tests est un exécutable, pas une suite xUnit.
dotnet-coverage collect "dotnet Tests/bin/Release/net10.0/CashDelivery.Tests.dll" -f cobertura -o reports/coverage.xml | tee reports/tests.log
grep -E '^[1-9][0-9]* regression checks passed' reports/tests.log >> "$GITHUB_STEP_SUMMARY"
python3 - <<'PY' >> "$GITHUB_STEP_SUMMARY"
from xml.etree import ElementTree
root = ElementTree.parse("reports/coverage.xml")
app = root.find(".//package[@name='BoutiqueApp']")
if app is None:
    raise SystemExit("Couverture de BoutiqueApp absente")
print(f"Couverture des lignes de BoutiqueApp : {float(app.attrib['line-rate']):.1%}")
PY
