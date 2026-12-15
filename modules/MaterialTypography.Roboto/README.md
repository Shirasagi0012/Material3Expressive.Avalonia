# Roboto font for Material3Expressive.Avalonia

Bundles static, normal-width Roboto fonts for the weights used by Material3Expressive typography tokens: Regular (400), Medium (500), and Bold (700).

Register with `AppBuilder.WithRobotoFont()` and use `fonts:Roboto#Roboto`.
The font files are licensed under the SIL Open Font License 1.1; see [OFL.txt](OFL.txt).

Requests for the registered Roboto family use the fixed Compose font matching order. Values up to 400 select Regular, 401 through 500 select Medium, and higher values select Bold. This fixes a flash of Bold during animations. For an exact static face, request its packaged weight explicitly. Other font collections retain their own matching rules. See [decision 51](../../docs/DECISIONS.md#51-内嵌-roboto-的中间字重本轮授权).
