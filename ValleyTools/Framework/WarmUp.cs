using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace ValleyTools.Framework
{
    /// <summary>Gets G-Core's code ready while the title screen shows. .NET turns each method into machine code the first time it
    /// runs, and the first F7 needs over a thousand of them at once, which froze the game for a second or two. This has them made ahead,
    /// on a low-priority thread. It runs none of them and reads nothing from the game.</summary>
    internal static class WarmUp
    {
        /// <summary>Set once everything is ready.</summary>
        internal static bool Done { get; private set; }

        /// <summary>Call this once every mod has made its patches: a small game method can be copied into the code that calls it, and a patch made later wouldn't reach that copy.</summary>
        public static void Start()
        {
            new Thread(Run) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "G-Core warm-up" }.Start();
        }

        private static void Run()
        {
            try
            {
                foreach (var method in Methods())
                {
                    try
                    {
                        RuntimeHelpers.PrepareMethod(method.MethodHandle);
                    }
                    catch (Exception)
                    {
                        // can't be made ahead: it's made when it first runs, as always
                    }
                }
                Done = true;
            }
            catch (Exception)
            {
                // only a head start: without it the first menu just opens slower
            }
        }

        /// <summary>The menu's own code first, then the pages'.</summary>
        private static IEnumerable<MethodBase> Methods()
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var type in typeof(WarmUp).Assembly.GetTypes().OrderBy(t => t.Namespace == typeof(WarmUp).Namespace ? 0 : 1))
            {
                if (type.ContainsGenericParameters)
                    continue;
                foreach (var method in type.GetMethods(all).Concat<MethodBase>(type.GetConstructors(all)))
                    if (!method.IsAbstract && !method.ContainsGenericParameters && method is not ConstructorInfo { IsStatic: true })
                        yield return method;
            }
        }
    }
}
