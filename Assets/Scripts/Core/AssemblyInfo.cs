using System.Runtime.CompilerServices;

// 테스트가 PuzzleModel(internal)과 세션이 같은 규칙을 쓰는지 직접 대조할 수 있게 한다 (docs/specs/_archive/m4-unity-view.md §5-3).
[assembly: InternalsVisibleTo("DBV.Core.Tests")]
