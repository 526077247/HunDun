# HunDun(混沌)

包含一个组件式UI框架

包含一个基于protobuf-net的导Excel配置、按需懒加载读配置工具

我是Unity引擎开发者-> [TaoTie(饕餮)](https://github.com/526077247/TaoTie)

我是Cocos引擎开发者-> [TaoWu(梼杌)](https://github.com/526077247/TaoWu)

我是UE引擎开发者-> [QiongQi(穷奇)](https://github.com/526077247/QiongQi)

## 使用说明

打开HunDun.sln，写完代码后右键Code工程编译会生成Code.dll到/Engine/AssetsPackage/Code/Hotfix/，运行时会加载dll

> 注意：`Engine/Mono.csproj`、`Code/Code.csproj`、`ThirdParty/ThirdParty.csproj` 的 `Godot.NET.Sdk` 版本必须一致且与本机 Godot 编辑器版本相同（当前 4.7.2）。热更 DLL 若引用了低版本 `GodotSharp`，`Assembly.Load` 后遍历类型会抛 `ReflectionTypeLoadException`。