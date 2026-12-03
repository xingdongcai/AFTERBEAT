#!/bin/zsh
prototype_root="${0:A:h:h}"
prototype_version="$(awk '$1 == "m_EditorVersion:" {print $2}' "$prototype_root/ProjectSettings/ProjectVersion.txt")"
prototype_sdk="/Applications/Unity/Hub/Editor/$prototype_version/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet"
if [[ ! -x "$prototype_sdk" ]]; then
  prototype_sdk="$(command -v dotnet)"
fi
if [[ ! -x "$prototype_sdk" ]]; then
  print '未找到 Unity 自带的 .NET SDK，请先安装工程对应的 Unity Editor。'
  exit 1
fi
export DOTNET_CLI_HOME="$prototype_root/.test-cache"
export DOTNET_GENERATE_ASPNET_CERTIFICATE=false
export DOTNET_NOLOGO=1
"$prototype_sdk" run --project "$prototype_root/Tools/CoreChecks/CoreChecks.csproj" --configuration Release
prototype_result=$?
if [[ -t 0 ]]; then read '?按回车关闭检验窗口…'; fi
exit "$prototype_result"
