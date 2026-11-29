// Полифиллы .NET Standard 2.1 (Unity): API, появившиеся в .NET 5+.
namespace System.Runtime.CompilerServices
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Aethelgard.BaseClass;
    using Aethelgard.Entities;
    using Aethelgard.Entities.Monsters;
    using Aethelgard.Structs;
    using Aethelgard.World;
    using Aethelgard.Systems;
    using Aethelgard.Data;
    using Aethelgard.Net;
    using Aethelgard.Audio;
    public static class IsExternalInit { }
}

// NetCompat перенесён из Shim в Core/Systems/NetCompat.cs: класс нужен
// обеим сборкам (Net/MonsterAI/PasswordHasher), а Shim компилируется
// только в Unity — десктоп не находил тип (CS0103).
