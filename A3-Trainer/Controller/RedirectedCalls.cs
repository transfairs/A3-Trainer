using System;
using System.Collections.Generic;
using System.Linq;

namespace A3_Trainer.Controller
{
    /// <summary>One CALL rel32 of the game that a stub takes over.</summary>
    internal sealed class RedirectedCall
    {
        /// <summary>The CALL instruction.</summary>
        internal uint Site { get; set; }
        /// <summary>The game function it calls.</summary>
        internal uint Original { get; set; }
        /// <summary>The offset in the stub it is sent to.</summary>
        internal int Entry { get; set; }
    }

    /// <summary>
    /// Several calls of the game sent to one stub, which starts with a signature so that a trainer started later finds it
    /// again. The redirects live in the running process only.
    /// </summary>
    internal sealed class RedirectedCalls
    {
        private readonly IGameMemory memory;
        private readonly IGameCode code;
        private readonly byte[] signature;
        private readonly IList<RedirectedCall> calls;

        /// <summary>The <paramref name="calls"/> that belong to the stub marked with <paramref name="signature"/>.</summary>
        internal RedirectedCalls(IGameMemory memory, IGameCode code, byte[] signature, IList<RedirectedCall> calls)
        {
            this.memory = memory;
            this.code = code;
            this.signature = signature;
            this.calls = calls;
        }

        /// <summary>The installed stub, or null.</summary>
        internal uint? Installed() => this.calls.Select(call => this.StubAt(call, this.Target(call))).FirstOrDefault(stub => stub.HasValue);

        /// <summary>
        /// The stub with every call sent to it, built by <paramref name="build"/> for its address if there is none yet.
        /// Null if a call isn't the game's own (another version, other tools) or can't be changed.
        /// </summary>
        internal uint? Install(Func<uint, byte[]> build)
        {
            var open = new List<RedirectedCall>();
            foreach (RedirectedCall call in this.calls)
            {
                uint? target = this.Target(call);
                if (target == call.Original)
                    open.Add(call);
                else if (!this.StubAt(call, target).HasValue)
                    return null;
            }
            uint? stub = this.Installed();
            if (!stub.HasValue)
            {
                byte[] content = build(0);
                stub = this.code.AllocateExecutable(content.Length);
                if (!stub.HasValue)
                    return null;
                this.memory.Write(stub.Value, build(stub.Value));
            }
            foreach (RedirectedCall call in open)
            {
                int rel = unchecked((int)(stub.Value + (uint)call.Entry - (call.Site + 5)));
                if (!this.code.WriteCode(call.Site + 1, BitConverter.GetBytes(rel)))
                    return null;
            }
            return stub;
        }

        private uint? Target(RedirectedCall call)
        {
            byte[] instruction = this.memory.Read(call.Site, 5);
            if (instruction == null || instruction[0] != 0xE8)
                return null;
            return unchecked((uint)(call.Site + 5 + BitConverter.ToInt32(instruction, 1)));
        }

        // The stub a call goes to, or null if it isn't ours.
        private uint? StubAt(RedirectedCall call, uint? target)
        {
            if (!target.HasValue || target.Value == call.Original)
                return null;
            uint stub = target.Value - (uint)call.Entry;
            byte[] start = this.memory.Read(stub, this.signature.Length);
            return start != null && start.SequenceEqual(this.signature) ? stub : (uint?)null;
        }
    }
}
