// Each track's runs live in their own file; joining them is one line each.
if (args.Length > 0 && args[0] == "battle") return Dirtside.Tool.BattleTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "war") return Dirtside.Tool.WarTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "map") return Dirtside.Tool.MapTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "factory") return Dirtside.Tool.FactoryTool.Run(args[1..]);
Console.Error.WriteLine("usage: Dirtside.Tool battle|war|map|factory ..."); return 2;
