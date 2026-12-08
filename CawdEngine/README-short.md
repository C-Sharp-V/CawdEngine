# Contract Analysis With Dafny - Engine

The CAWD engine is a library that takes a C# code base, translates it to Dafny (using the CAWD Translation Library), runs the Dafny compiler and remaps errors it reports to the original C# code.

## Requirements

This library requires [Dafny](https://dafny.org/) 4.11. To install Dafny, use `dotnet tool install --global dafny --version 4.11.0` or follow more detailed instructions in their [installation page](https://dafny.org/latest/Installation).
