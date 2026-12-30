using System;
using System.Collections.Generic;

namespace A3_Trainer.Controller
{
    /// <summary>Minimal x86 emitter for the trainer's stubs: raw bytes, labels and rel32 jumps resolved at <see cref="Build"/>.</summary>
    internal sealed class X86
    {
        private readonly List<byte> bytes = new List<byte>();
        private readonly Dictionary<string, int> labels = new Dictionary<string, int>();
        private readonly List<KeyValuePair<int, string>> fixups = new List<KeyValuePair<int, string>>();

        /// <summary>Appends raw bytes.</summary>
        public X86 Op(params byte[] op) { this.bytes.AddRange(op); return this; }

        /// <summary>Appends a little-endian dword.</summary>
        public X86 U32(uint value) { this.bytes.AddRange(BitConverter.GetBytes(value)); return this; }

        /// <summary>Appends a little-endian word.</summary>
        public X86 U16(ushort value) { this.bytes.AddRange(BitConverter.GetBytes(value)); return this; }

        /// <summary>Marks the current position as <paramref name="name"/> for jumps.</summary>
        public X86 Label(string name) { this.labels[name] = this.bytes.Count; return this; }

        /// <summary>Jcc rel32 (0F cc) to a label.</summary>
        public X86 Jcc(byte condition, string label) => this.Op(0x0F, condition).Rel(label);

        /// <summary>jmp rel32 to a label.</summary>
        public X86 Jmp(string label) => this.Op(0xE9).Rel(label);

        /// <summary>call rel32 to a label.</summary>
        public X86 Call(string label) => this.Op(0xE8).Rel(label);

        /// <summary>mov eax, target; call eax; add esp, 4 * arguments (cdecl).</summary>
        public X86 Call(uint target, int arguments) => this.Op(0xB8).U32(target).Op(0xFF, 0xD0, 0x83, 0xC4, (byte)(arguments * 4));

        /// <summary>mov eax, target; call eax - for a function that cleans up its own arguments (thiscall/stdcall).</summary>
        public X86 CallCalleeCleans(uint target) => this.Op(0xB8).U32(target).Op(0xFF, 0xD0);

        private X86 Rel(string label)
        {
            this.fixups.Add(new KeyValuePair<int, string>(this.bytes.Count, label));
            return this.U32(0);
        }

        /// <summary>The code with every jump resolved to its label.</summary>
        public byte[] Build()
        {
            byte[] code = this.bytes.ToArray();
            foreach (KeyValuePair<int, string> fixup in this.fixups)
            {
                int rel = this.labels[fixup.Value] - (fixup.Key + 4);
                Array.Copy(BitConverter.GetBytes(rel), 0, code, fixup.Key, 4);
            }
            return code;
        }
    }
}
