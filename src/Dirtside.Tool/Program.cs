// Each track's runs live in their own file; joining them is one line each.
if (args.Length > 0 && args[0] == "battle") return Dirtside.Tool.BattleTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "war") return Dirtside.Tool.WarTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "planet") return Dirtside.Tool.PlanetTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "map") return Dirtside.Tool.MapTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "factory") return Dirtside.Tool.FactoryTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "supply") return Dirtside.Tool.SupplyTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "whole") return Dirtside.Tool.WholeTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "save") return Dirtside.Tool.SaveTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "hive") return Dirtside.Tool.HiveTool.Run(args[1..]);
if (args.Length > 0 && args[0] == "heights") return Dirtside.Tool.HeightsTool.Run(args[1..]); // look-sheet W1: the game's land for Blender
Console.Error.WriteLine("usage: Dirtside.Tool battle|war|planet|map|save|supply|factory|hive|heights ..."); return 2;
