using A3_Trainer.Model;
using System;

namespace A3_Trainer.Controller
{
    /// <remarks>A club's manager and trainer and the board's dismissal of computer coaches.</remarks>
    internal sealed partial class A3Game
    {
        /// <summary>The value that makes the board dismiss a coach at its next check (a majority of the votes).</summary>
        internal const int DismissVote = 100;

        /// <summary>
        /// The club's manager and trainer, from the loaded copy while the game has the club loaded (that is what it
        /// uses), otherwise from the record; null if the key names no club.
        /// </summary>
        internal ClubStaff ReadStaff(ClubKey key)
        {
            uint? record = this.ClubAddress(key);
            if (!record.HasValue)
                return null;
            uint copy = this.ClubCopy(key);
            uint at = copy != 0 ? copy : record.Value;
            int Word(int recordOffset, int copyOffset) => (short)this.ReadUInt16(at + (uint)(copy != 0 ? copyOffset : recordOffset));
            int Byte(int recordOffset, int copyOffset) => this.ReadByte(at + (uint)(copy != 0 ? copyOffset : recordOffset));

            var staff = new ClubStaff
            {
                Key = key,
                Both = Word(A3Addresses.ClubCoachBoth, A3Addresses.ClubCopyCoachBoth),
                Manager = Word(A3Addresses.ClubCoachManager, A3Addresses.ClubCopyCoachManager),
                Trainer = Word(A3Addresses.ClubCoachTrainer, A3Addresses.ClubCopyCoachTrainer),
                HumanManager = Byte(A3Addresses.ClubHumanManager, A3Addresses.ClubCopyHumanManager),
                HumanTrainer = Byte(A3Addresses.ClubHumanTrainer, A3Addresses.ClubCopyHumanTrainer),
                DismissManager = Byte(A3Addresses.ClubDismissManager, A3Addresses.ClubCopyDismissManager),
                DismissTrainer = Byte(A3Addresses.ClubDismissTrainer, A3Addresses.ClubCopyDismissTrainer),
            };
            staff.ManagerName = this.StaffName(staff.HumanManager, staff.Manager != 0 ? staff.Manager : staff.Both);
            staff.TrainerName = this.StaffName(staff.HumanTrainer, staff.Trainer != 0 ? staff.Trainer : staff.Both);
            return staff;
        }

        /// <summary>
        /// Lets the board dismiss the club's computer manager and/or trainer at its next check, as with a majority of
        /// the shareholders' votes; false clears a dismissal not yet made. Roles held by a human manager stay as they are.
        /// </summary>
        internal void SaveStaff(ClubStaff original, bool dismissManager, bool dismissTrainer)
        {
            int manager = dismissManager && original.ManagerDismissable ? DismissVote : 0;
            int trainer = dismissTrainer && original.TrainerDismissable ? DismissVote : 0;
            this.WriteClubField(original.Key, A3Addresses.ClubDismissManager, A3Addresses.ClubCopyDismissManager, original.DismissManager, manager);
            this.WriteClubField(original.Key, A3Addresses.ClubDismissTrainer, A3Addresses.ClubCopyDismissTrainer, original.DismissTrainer, trainer);
        }

        /// <summary>The years a coach's contract can still run, as in the contracts the game itself offers.</summary>
        internal const int CoachContractYears = 5;

        /// <summary>The club's assistant coach or goalkeeping coach, or null if it has none.</summary>
        internal AssistantCoach ReadAssistantCoach(ClubKey key, bool goalkeeping)
        {
            uint? record = this.ClubAddress(key);
            if (!record.HasValue)
                return null;
            uint copy = this.ClubCopy(key);
            int number = copy != 0
                ? this.ReadUInt16(copy + (uint)(goalkeeping ? A3Addresses.ClubCopyGoalkeepingCoach : A3Addresses.ClubCopyAssistantCoach))
                : this.ReadUInt16(record.Value + (uint)(goalkeeping ? A3Addresses.ClubGoalkeepingCoach : A3Addresses.ClubAssistantCoach));
            if (number == 0 || number >= (goalkeeping ? A3Addresses.GoalkeepingCoachSlots : A3Addresses.TrainerSlots))
                return null;
            uint entry = CoachEntry(goalkeeping, number);
            if (this.memory.Read(entry, A3Addresses.TrainerSize) == null)
                return null;
            return new AssistantCoach
            {
                Goalkeeping = goalkeeping,
                Number = number,
                FirstName = this.ReadName(this.ReadUInt16(entry)),
                LastName = this.ReadName(this.ReadUInt16(entry + 2)),
                Competence = this.ReadByte(entry + A3Addresses.CoachCompetence),
                Reputation = this.ReadByte(entry + A3Addresses.CoachReputation),
                ContractEnd = this.BaseYear() + this.ReadByte(entry + A3Addresses.CoachContractYears),
                Salary = (int)this.ReadUInt32(entry + A3Addresses.CoachSalary),
            };
        }

        /// <summary>Writes what changed between the two states of a coach; an empty name keeps the old one.</summary>
        internal void SaveAssistantCoach(AssistantCoach original, AssistantCoach edited)
        {
            uint entry = CoachEntry(original.Goalkeeping, original.Number);
            string first = edited.FirstName.Trim(), last = edited.LastName.Trim();
            if (first.Length > 0 && first != original.FirstName)
                this.WriteNameIndex(entry, this.NameIndex(first));
            if (last.Length > 0 && last != original.LastName)
                this.WriteNameIndex(entry + 2, this.NameIndex(last));
            if (edited.Competence != original.Competence)
                this.memory.Write(entry + A3Addresses.CoachCompetence, new[] { (byte)edited.Competence });
            if (edited.Reputation != original.Reputation)
                this.memory.Write(entry + A3Addresses.CoachReputation, new[] { (byte)edited.Reputation });
            if (edited.ContractEnd != original.ContractEnd)
                this.memory.Write(entry + A3Addresses.CoachContractYears, new[] { (byte)(edited.ContractEnd - this.BaseYear()) });
            if (edited.Salary != original.Salary)
                this.memory.Write(entry + A3Addresses.CoachSalary, BitConverter.GetBytes(edited.Salary));
        }

        private static uint CoachEntry(bool goalkeeping, int number) =>
            (goalkeeping ? A3Addresses.GoalkeepingCoachList : A3Addresses.TrainerList) + (uint)(number * A3Addresses.TrainerSize);

        // A human manager's name, or a computer coach's from the trainer list.
        private string StaffName(int human, int coach)
        {
            if (human >= 1 && human <= A3Addresses.MaxManagers)
            {
                string first = this.ReadString(this.ManagerField(human, A3Addresses.ManagerFirstName), A3Addresses.ManagerFirstNameSize);
                string last = this.ReadString(this.ManagerField(human, A3Addresses.ManagerLastName), A3Addresses.ManagerLastNameSize);
                return (first + " " + last).Trim();
            }
            if (coach <= 0 || coach >= A3Addresses.TrainerSlots)
                return "";
            uint entry = A3Addresses.TrainerList + (uint)(coach * A3Addresses.TrainerSize);
            return (this.ReadName(this.ReadUInt16(entry)) + " " + this.ReadName(this.ReadUInt16(entry + 2))).Trim();
        }
    }
}
