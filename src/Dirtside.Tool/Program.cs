// Each track's runs live in their own file; joining them is one line each.
if (args.Length > 0 && args[0] == "factory") return Dirtside.Tool.FactoryTool.Run(args[1..]);
Console.Error.WriteLine("usage: Dirtside.Tool factory ..."); return 2;
