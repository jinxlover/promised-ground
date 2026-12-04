// Each track's runs live in their own file; joining them is one line each.
if (args.Length > 0 && args[0] == "battle") return Dirtside.Tool.BattleTool.Run(args[1..]);
Console.Error.WriteLine("usage: Dirtside.Tool battle ..."); return 2;
