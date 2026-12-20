using System.Runtime.CompilerServices;

// 测试程序集需要构造/驱动内部模型（Pawn、占用表等），业务运行时仍保持字段只读。
[assembly: InternalsVisibleTo("GameScripts.Editor")]
[assembly: InternalsVisibleTo("GameLogic.Core.Tests")]
[assembly: InternalsVisibleTo("GameScripts.Framework.PlayMode.Tests")]
[assembly: InternalsVisibleTo("GameScripts.Input.Tests")]
