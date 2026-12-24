using A3_Trainer.Model;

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
