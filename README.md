# Contract Analysis With Dafny - Engine

[![Build status](https://ci.appveyor.com/api/projects/status/l5ma2tkvbcpqpvjh?svg=true)](https://ci.appveyor.com/project/dlebansais/cawdengine)
[![codecov](https://codecov.io/gh/C-Sharp-V/CawdEngine/graph/badge.svg?token=BXDV75AV6B)](https://codecov.io/gh/C-Sharp-V/CawdEngine)
[![CodeFactor](https://www.codefactor.io/repository/github/c-sharp-v/cawdengine/badge)](https://www.codefactor.io/repository/github/c-sharp-v/cawdengine)
[![Mutation testing badge](https://img.shields.io/endpoint?style=flat&url=https%3A%2F%2Fbadge-api.stryker-mutator.io%2Fgithub.com%2FC-Sharp-V%2FCawdEngine%2Fmaster)](https://dashboard.stryker-mutator.io/reports/github.com/C-Sharp-V/CawdEngine/master)
[![NuGet](https://img.shields.io/nuget/v/C-Sharp-V.CawdEngine.svg)](https://www.nuget.org/packages/C-Sharp-V.CawdEngine)

The CAWD engine is a library that takes a C# code base, translates it to Dafny (using the CAWD Translation Library), runs the Dafny compiler and remaps errors it reports to the original C# code.

## Requirements

This library requires [Dafny](https://dafny.org/) 4.11. To install Dafny, use `dotnet tool install --global dafny --version 4.11.0` or follow more detailed instructions in their [installation page](https://dafny.org/latest/Installation).
