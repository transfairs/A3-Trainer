using System.Collections.Generic;

namespace A3_Trainer.Controller
{
    /// <summary>
    /// Fixed addresses and record layouts of Anstoss 3 v1.40 (the anstoss3.exe for Windows 8 and
    /// later, 4,980,803 bytes, built July 2003). Found with Ghidra and checked against a running
    /// game; the research notes are in the local re/anstoss3/STRUKTUREN.md. The CD exes (v1.0 and
    /// the official patch 1.10) are separate builds with a different layout and are not supported.
    /// </summary>
    internal static class A3Addresses
    {
        // --- Build check: vtables the first slot of each array must carry.
        internal const uint PlayerVtable = 0x0083271C;   // CDatenSpieler
        internal const uint ClubVtable = 0x008317AC;     // CDatenMannschaft

        // --- Player records (CDatenSpieler), indexed by player number.
        internal const uint PlayerArray = 0x00C02550;
        internal const int PlayerSize = 0x354;
        internal const int PlayerSlots = 17006;

        // --- Name table: char* per name; players store first/last name indices into it.
        internal const uint NameTable = 0x019D3B68;
        internal const int NameTableSlots = 34000;        // room up to the next global (0x019F4ED8); the database fills 19,866

        // --- Name pool: the strings behind the name table, one after another (index order). A save game
        // stores count, size and the pool and rebuilds the table from it on loading (FUN_00678F07), so a
        // name appended like the game does (FUN_0068F8A0) is kept.
        internal const uint NamePool = 0x00BA10D0;
        internal const int NamePoolWrite = 0x20;          // char*, end of the used part
        internal const int NamePoolData = 0x28;           // first string
        internal const int NamePoolCount = 0x3D0B8;      // word, number of names; also the end of the pool
        internal const uint NameCount = 0x00BDE190;       // word, copy of the count set on loading
        internal const int MaxNameLength = 20;            // longest name of the database

        // --- First names for relatives: per name country 100 words (name table indices), see FUN_0067503A.
        internal const uint FirstNameLists = 0x00B9F048;
        internal const int FirstNameListSize = 100;
        internal const int MaxChildren = 5;                // children a player can have (record +0x174 holds their birth dates)

        // --- Country names: char* per country number (nationalities and clubs); the next table starts at ClubIndexTable.
        internal const uint CountryNames = 0x00AE5940;
        internal const int CountrySlots = 364;

        // --- Five-year ranking of the European cups (5-Jahreswertung, statistics page FUN_0045FAC1): 37 entries
        // {word country, word, float total, float season dropped out, 5 floats finished seasons (oldest first), float
        // running season}, in rank order. At the season end the game shifts the seasons, sums the five into the total,
        // clears the running one (FUN_00423CAD) and sorts by the total (FUN_00423BD5); the European places follow
        // the order (FUN_006B9C81).
        internal const uint CountryRanking = 0x00B5D1A8;
        internal const int CountryRankingSlots = 37;
        internal const int CountryRankingSize = 0x24;

        // --- League TV money. At the season start (FUN_00672839) a club in a played league gets the factor of its league
        // times TvMoneyUnit DM: the plan (record ClubTvMoneyPlan) and the season's bookings (ClubTvMoney, part of the bank
        // balance) both get the amount. The factors are ints, the slot is the first slot of the club's country (word per
        // table country at 0x0089DD50, the game's countries mapped to them by the byte table 0x00AE5D0C) plus its league
        // level. The table is the exe's static data: the game sets it back whenever it starts.
        internal const uint TvMoneyFactors = 0x008A0308;
        internal const int TvMoneySlots = 23;
        internal const uint TvMoneyUnit = 0x00A3B3BC;    // int, DM per factor point (10000 with DM)
        internal const int ClubTvMoneyPlan = 0x3B0;      // club record: int; the copy's is 0x278 lower (ClubCopyFinanceShift)
        internal const int ClubTvMoney = 0x4B8;
        // Youth budget of the season settings (IDC_SAISONS_EINST_BETRAG_JUGEND), DM; copy +0x1A8. The game rolls new youth
        // players' talents with it (YouthTalent).
        internal const int ClubYouthBudget = 0x420;

        // --- Working-copy cache ("CSpieler"): binary tree, the game edits players of the loaded
        // teams (own squad, next opponent) here and writes them back to the record on save.
        internal const uint PlayerCacheRoot = 0x00A3D3C4;
        internal const int CacheNodeLeft = 0x0;
        internal const int CacheNodeRight = 0x4;
        internal const int CacheNodeEntry = 0xC;
        internal const int CacheEntryIndex = 0x0;        // word, player number
        internal const int CacheEntryCompact = 0x8;      // compact player data starts here
        internal const int CompactSize = 0xD0;

        // --- Clubs (CDatenMannschaft), indexed by club number.
        internal const uint ClubArray = 0x01A72FF8;
        internal const int ClubSize = 0x990;
        internal const int ClubCount = 492;
        internal const uint ClubIndexTable = 0x00AE5EF0;  // word per country: first club number

        // --- National teams (CDatenMannschaft like the clubs), one per country number. Their squad is the list of
        // player numbers at SquadPlayers (FUN_00635F76 loads it); club squads come from the players' club fields.
        internal const uint NationalArray = 0x00A9D660;
        internal const int NationalSize = 0x990;
        internal const int NationalCount = 117;
        internal const int SquadCount = 0x112;            // word
        internal const int SquadPlayers = 0x1F2;          // word per player
        internal const int MaxNationalSquad = 47;         // room up to the next field
        internal const int ClubName = 0x20;        // char[20]
        internal const int ClubShortName = 0x34;   // char[4]
        internal const int ClubCity = 0x38;        // char[20]
        internal const int ClubNameSize = 20;
        internal const int ClubShortNameSize = 4;
        // Licence byte (FUN_0063E470): bits 0-1 points deducted this season (x3, every table build FUN_007293EA),
        // bits 2-3 next season's deduction (moved down at the season start, FUN_00772BEE), 0x80 no licence:
        // last in the table and relegated at the season change; 0x10/0x20 only pick the news text.
        internal const int ClubLicence = 0x12A;
        internal const int ClubTrouble = 0x12C;    // bits 0-4: trouble with the association (Tables.AssociationLevel), higher bits game state
        internal const int ClubImage = 0x138;      // byte, 10-50, see Tables.ClubImages
        // Identity as the database import fills it (FUN_0068D411).
        internal const int ClubFanName = 0x6A;     // char[], what the fans are called ("Bayern", "Pfälzer")
        internal const int ClubFanNameSize = 20;
        internal const int ClubFanCrowd = 0x11C;   // byte, Tables.FanCrowds, 0 = most fans
        internal const int ClubFanType = 0x11D;    // byte, Tables.FanTypes (texts 3513-3520)
        internal const int ClubFriend = 0x121;     // signed byte, number in the own country of the club with a fan friendship, -1 = none
        internal const int ClubRival = 0x122;      // signed byte, number in the own country of the arch rival, -1 = none
        internal const int ClubBoard = 0x123;      // byte, Tables.Boards; club actions move it by one (FUN_005F4C42)
        internal const int ClubOwnCountry = 0x12D; // byte, the club's country
        internal const int ClubFinancialPower = 0x875; // byte, Tables.FinancialPowers; base of the club's spending (FUN_0069D1E4)
        internal const int ClubMaxFanCrowd = 0x876;    // byte, Tables.FanCrowds; the fan crowd never gets better than this
        internal const int ClubHooligans = 0x877;      // byte, Tables.Hooligans
        internal const int ClubMediaCity = 0x878;      // byte, 1 = the club's city is a media city (more trouble with the press)
        internal const int ClubRegionSouth = 2;        // bit of ClubPublic: the club belongs to the south (editor "Nord/Süd")
        // Eternal table of the first division (dwords; database import FUN_0068D411, order as the statistics use it).
        internal const int ClubEternalGoals = 0x87C;
        internal const int ClubEternalConceded = 0x880;
        internal const int ClubEternalGames = 0x884;
        internal const int ClubEternalPoints = 0x888;
        // President and opposition leader: {word first name index, word last name index, byte day, byte month,
        // word year of birth}. When the opposition takes over, the game swaps both (FUN_0069B7DF). Only in the record.
        internal const int ClubPresident = 0x8F0;
        internal const int ClubOpposition = 0x8F8;
        internal const int ClubFounded = 0x920;    // byte day, byte month, word year (FUN_0069D6E2)
        // Will to win: signed words, the base the game works out from the squad (FUN_0069EEEB) and what events add to
        // it; the game uses their sum limited to 0-200, national teams always 150 (FUN_0069EE6D). Only in the record.
        internal const int ClubWinningBase = 0x958;
        internal const int ClubWinningBonus = 0x95A;
        // Mood (byte) and respect of the opponents (word), 0-200, as the team comparison shows them (FUN_004ADE66);
        // copied to and from the working copy (FUN_0063B75A / FUN_0063C908).
        internal const int ClubMood = 0xC4;
        internal const int ClubRespect = 0xB6;
        // Two jersey sets of 4 bytes (DB +0x7E/+0x82, FUN_0068D411), in the editor's terms (Editor.exe tables at
        // 0x513060/0x513094): {pattern << 4 | shirt colour, shorts colour, ringed socks 0x10 | socks colour, stripe colour}.
        internal const int ClubJerseys = 0x114;
        internal const int ClubJerseysSize = 8;

        // --- Working copies of the loaded clubs (own club, next opponent; FUN_00639E63): 6 entries of
        // 12 bytes {used, country, number, ...; object pointer at +8}. The game writes the object back to
        // the record (FUN_0063C908), so the trainer writes both.
        internal const uint ClubCache = 0x00A6AB10;
        internal const int ClubCacheSlots = 6;
        internal const int ClubCacheEntrySize = 12;
        internal const int ClubCacheObject = 8;
        internal const int ClubCopyName = 0x02;    // copied from the record when the club is loaded (FUN_0063B75A)
        internal const int ClubCopyLicence = 0x100;
        internal const int ClubCopyTrouble = 0x102;
        internal const int ClubCopyImage = 0x10F;
        internal const int ClubCopyMood = 0x9E;
        internal const int ClubCopyRespect = 0x92;
        internal const int ClubCopyJerseys = 0xE4;   // the 8 jersey bytes, copied as a block (FUN_0063B75A / FUN_0063C908)
        internal const int ClubCopyFanCrowd = 0xEC;
        internal const int ClubCopyFanType = 0xED;
        internal const int ClubCopyFriend = 0xF3;
        internal const int ClubCopyRival = 0xF4;
        internal const int ClubCopyBoard = 0xF5;
        internal const int ClubCopyHooligans = 0xF0;
        internal const int ClubCopyMediaCity = 0xF1;
        internal const int ClubCopyNumber = 0x103;   // byte, number in the country
        internal const int ClubCopyCountry = 0x104;  // byte
        // The club's management (FUN_00751CAD, copy written back by FUN_0063C908): computer coaches as trainer list
        // numbers (words), the human managers in charge (bytes, 1-4, 0 = none) and the shareholders' vote to dismiss
        // (bytes, percent of the shares; the board dismisses at its check when above 50, FUN_00752188 / FUN_00752258 /
        // FUN_007520C9). The game counts the votes in the depots for the manager only (FUN_00406BAF).
        internal const int ClubCoachBoth = 0x9C, ClubCopyCoachBoth = 0x7E;           // computer manager and trainer in one
        internal const int ClubCoachManager = 0x9E, ClubCopyCoachManager = 0x80;
        internal const int ClubCoachTrainer = 0xA0, ClubCopyCoachTrainer = 0x82;
        internal const int ClubAssistantCoach = 0xA2, ClubCopyAssistantCoach = 0x84;
        internal const int ClubGoalkeepingCoach = 0xA4, ClubCopyGoalkeepingCoach = 0x86;
        internal const int ClubHumanManager = 0xA8, ClubCopyHumanManager = 0x8A;
        internal const int ClubHumanTrainer = 0xA9, ClubCopyHumanTrainer = 0x8B;
        internal const int ClubDismissManager = 0xB2, ClubCopyDismissManager = 0x90;
        internal const int ClubDismissTrainer = 0xB3, ClubCopyDismissTrainer = 0x91;
        // Finances: 250 dwords from the record's +0x488, the copy's +0x210 (FUN_0063C908); the first is the wealth at
        // the start of the season, the bank balance is it plus the season's bookings after it.
        internal const int ClubSeasonStartMoney = 0x488;
        internal const int ClubCopySeasonStartMoney = 0x210;
        // Sponsor contracts in that block (record offset; the copy's is 0x278 lower), each {byte partner (1-based name
        // index), byte years left, word, dword DM per season} as the offer page shows them (FUN_004DF961, offers at
        // 0x1BE0E08). 0 years means no contract (FUN_006741BE). Without a board contract it
        // sums up the single boards instead (FUN_0061F4E6); without an outfitter it pays nothing (FUN_0061F572).
        internal const int ClubAdsYears = 0x819;
        internal const int ClubAds = 0x81C;
        internal const int ClubOutfitterYears = 0x829;
        internal const int ClubOutfitter = 0x82C;
        internal const int ClubCopyFinanceShift = ClubSeasonStartMoney - ClubCopySeasonStartMoney;
        // Loans in that block: 8 slots of 0x18 bytes {qword DM, 3 words rates, byte rate in force, byte flags (bit 0 running,
        // bit 1 taken by the bank itself), word, word last interest day, word end day}. The bank balance counts them as
        // money in (FUN_0061FD97 via FUN_006488CA); the daily interest is FUN_006482A6.
        internal const int ClubLoans = 0x590;
        internal const int ClubLoanSlots = 8;
        internal const int ClubLoanSize = 0x18;
        internal const int ClubLoanFlags = 0x0F;
        // Investments in that block: 6 slots of 0x18 bytes {qword DM paid in, qword base, word partner index at purchase,
        // byte partner, byte flags (bit 0 running), word quarter day of purchase}; filled by FUN_00444359. The bank
        // balance counts their value as money out (FUN_0061FD97 via FUN_00648947), selling books the gain.
        internal const int ClubInvestments = 0x650;
        internal const int ClubInvestmentSlots = 6;
        internal const int ClubInvestmentSize = 0x18;
        internal const int InvestmentBase = 0x08;
        internal const int InvestmentIndex = 0x10;
        internal const int InvestmentPartner = 0x12;
        internal const int InvestmentFlags = 0x13;
        internal const int InvestmentDay = 0x14;
        // Overdraft (Dispokredit) as a word in steps of OverdraftUnit DM (shown on the balance page in brackets).
        internal const int ClubOverdraft = 0x768;
        internal const int OverdraftUnit = 100000;

        // --- Interest rates for every club, in hundredths of a percent (FUN_006482A6, moved by +-0.25 by FUN_006489C8):
        // beyond the overdraft ("Zinssatz" on the balance page), on credit, within the overdraft ("Dispokredit"), and the
        // base rate of new loans (FUN_00647D6E: less for longer terms; a loan keeps the rates it was taken with).
        internal const uint InterestRate = 0x00B5CC80;
        internal const uint SavingsRate = 0x00B5CC82;
        internal const uint OverdraftRate = 0x00B5CC84;
        internal const uint LoanRate = 0x00B5CC86;
        internal const uint DepositRate = 0x00B5CC8A;   // Tagesgeld: the first partner's index grows by a quarter of it each quarter
        // The current index of every investment partner (dwords, 1000 at the start), shared by all clubs.
        internal const uint InvestmentIndices = 0x00B5CC8C;
        // Day and month of the current date (words); an investment keeps the day of its quarter (FUN_00676A74).
        internal const uint CurrentDay = 0x00B5CBDA;
        internal const uint CurrentMonth = 0x00B5CBDC;
        // Byte, the new game's option "mit Entlassungen" (FUN_00787D4C); with 0 the board never dismisses a manager
        // (below 81 % trust, FUN_0075133E) and the game says so.
        internal const uint Dismissals = 0x00B5D158;
        // Pointer to the questions of the running interview (texte\interv.saq, FUN_0065F0B8), 0 outside interviews.
        internal const uint InterviewBuffer = 0x00B62898;

        // --- Stock market (object at StockMarket, FUN_00406201 lists or updates a club's stock): the number of stocks,
        // then one entry each {char[] name, word country (-1 = a company), word club, int shares issued, word week
        // (index of the current price in the history), word, int shares on offer, float trend, float max, float min,
        // float[52] prices by week}. Only clubs that are an AG (record +0x924 bit 0) have one.
        internal const uint StockMarket = 0x008BE408;
        internal const int StockCount = 0x20;
        internal const int StockEntries = 0x34;
        internal const int StockSize = 0x108;
        internal const int StockNameSize = 0x1C;
        internal const int StockCountry = 0x1C;
        internal const int StockClub = 0x1E;
        internal const int StockShares = 0x20;
        internal const int StockWeek = 0x24;
        internal const int StockHistory = 0x38;
        internal const int StockWeeks = 52;
        internal const int StockOnOffer = 0x28;
        internal const int StockMax = 0x30;
        internal const int StockMin = 0x34;
        // A new club stock as the game's flotation (balance page, FUN_00406201 -> FUN_00404DCD): week index 0x33 minus the
        // first weekly step, shares on offer like the game's weekly step gives a club. Room after the 197 stocks of a
        // new career is zero up to the depots; the trainer stops well before.
        internal const int StockNewWeek = 0x32;
        internal const int StockNewOnOffer = 2100;
        internal const int StockLimit = 250;
        internal const int ClubAmateurs = 0x873;   // record: number in the country of the club's amateur team, 255 = none
        internal const int ClubPublic = 0x924;     // record: bit 0 = the club is an AG, bit 1 = south (database import FUN_0068D411)

        // The transfer list (object; FUN_00758B34 adds a player, FUN_007589BD/FUN_00758A1F copy it for the save game): the
        // number of entries, then up to 400 entries {word player, byte country, byte, word club, byte position, byte
        // strength, byte potential (FUN_006FF516), byte, word day listed, byte kind (1 = for sale), byte, word form value
        // (FUN_00708B80), int, int, word}. Listed players also carry StatusFlag.OnTransferList.
        internal const uint TransferList = 0x01C49278;
        internal const int TransferListCount = 0x20;
        internal const int TransferListEntries = 0x28;
        internal const int TransferListEntrySize = 0x1C;
        internal const int TransferListMax = 400;

        // Each human manager's career ("Persönliche Erfolge -> Trainererfolge", FUN_00582203 via FUN_006311DA/FUN_006313F8):
        // one record per manager from ManagerCareer, ManagerCareerStride apart. Words of titles and honours (CareerTitles),
        // then the list of titles, dismissals, resignations, the number of stations (byte) and the stations.
        internal const uint ManagerCareer = 0x00A4DE78;
        internal const int ManagerCareerStride = 0x874;
        internal const int CareerDismissed = 0x1BA;
        internal const int CareerResigned = 0x1BC;
        internal const int CareerStations = 0x1C2;
        /// <summary>Offset and caption of each title counter in the career record, in the page's order.</summary>
        internal static readonly KeyValuePair<int, string>[] CareerTitles =
        {
            new KeyValuePair<int, string>(0x00, "Meisterschaften"),
            new KeyValuePair<int, string>(0x02, "Pokalsiege"),
            new KeyValuePair<int, string>(0x04, "Finalteilnahmen"),
            new KeyValuePair<int, string>(0x06, "Liga-/Supercupsiege"),
            new KeyValuePair<int, string>(0x08, "EU-Meisterpokal-Siege"),
            new KeyValuePair<int, string>(0x0A, "Finalteilnahmen CL"),
            new KeyValuePair<int, string>(0x0C, "Europapokale"),
            new KeyValuePair<int, string>(0x0E, "Finalteilnahmen EP"),
            new KeyValuePair<int, string>(0x12, "Europäische Supercups"),
            new KeyValuePair<int, string>(0x14, "Weltpokale"),
            new KeyValuePair<int, string>(0x1A, "Europameisterschaften"),
            new KeyValuePair<int, string>(0x1C, "Finalteilnahmen EM"),
            new KeyValuePair<int, string>(0x1E, "Weltmeisterschaften"),
            new KeyValuePair<int, string>(0x20, "Finalteilnahmen WM"),
            new KeyValuePair<int, string>(0x22, "Trainer des Monats"),
            new KeyValuePair<int, string>(0x24, "Manager des Jahres"),
        };
        // Games and wins as trainer in the managers' data (FUN_006A5E3D and the next ones): league as two dwords, then
        // cup, European cup and internationals as word pairs.
        internal const int ManagerDataLeagueGames = 0x23C;
        internal const int ManagerDataCupGames = 0x244;

        // Each human manager's depot (FUN_00406A26, FUN_0040689A; this = Depot + (manager - 1) * DepotStride): a "used"
        // byte per slot from DepotUsed, the slots from DepotSlotsAt {int stock, float purchase price, int shares, int}.
        // The game fills the slots from the last one.
        internal const uint Depot = 0x008DC6E0;
        internal const int DepotStride = 0x374;
        internal const int DepotUsed = 0x20;
        internal const int DepotSlotsAt = 0x54;
        internal const int DepotSlots = 50;
        internal const int DepotSlotSize = 0x10;

        // --- Human managers (hot seat, up to 4). The constants below are manager 1's fields; manager n's are
        // (n - 1) * ManagerStride further. The game works on these objects only while it holds them (reference
        // count above 0, FUN_006A426B) and writes them back to the managers' data on every release
        // (FUN_006A4930); ManagerDataMap says where each field lies there.
        internal const uint Manager = 0x01B995E8;
        internal const int ManagerStride = 0x1A70;
        internal const int ManagerDataStride = 0x2158;
        internal const uint ManagerReferences = 0x01B9FFAA;   // word per manager number (1-4)
        internal const uint ManagerCount = 0x00B5CBCE;        // word, number of human managers
        internal const uint ManagerOrder = 0x00B5CB90;        // word per turn (1-4): manager number (FUN_006A421A)
        internal const int MaxManagers = 4;
        /// <summary>{object offset, data offset, length} of every field the trainer uses (FUN_006A426B).</summary>
        internal static readonly int[][] ManagerDataMap =
        {
            new[] { 0x00, 0x20, 10 },       // first name
            new[] { 0x0A, 0x2A, 16 },       // last name
            new[] { 0x1E, 0x3E, 2 },        // club country
            new[] { 0x20, 0x40, 2 },        // club number
            new[] { 0x22, 0x42, 2 },        // manager level at +0x23
            new[] { 0x32, 0x13E, 2 },       // nerves
            new[] { 0x38, 0x144, 2 },       // manager years
            new[] { 0x3A, 0x146, 3 },       // popularity
            new[] { 0x50, 0x17C, 0x20 },    // contract
            new[] { 0x98, 0x138, 4 },       // private money
            new[] { 0x9C, 0x1A4, 6 },       // board trust
            new[] { 0x17BC, 0x19CC, 0x1E }, // level flags at +0x17D9
            new[] { 0x17FA, 0x54, 0xE0 },   // competencies
        };

        // --- Fields of human manager 1.
        internal const uint ManagerFirstName = 0x01B995E8;   // char[10]
        internal const uint ManagerLastName = 0x01B995F2;    // char[16]
        internal const int ManagerFirstNameSize = 10;
        internal const int ManagerLastNameSize = 16;

        // --- Trainer list (FUN_006317C6): 0x54 bytes per trainer, numbers 1 to 0x5DB; first and last name
        // as name table indices (words at +0 and +2). Number 0 is "Der Teamchef".
        internal const uint TrainerList = 0x00BE3940;
        internal const int TrainerSize = 0x54;
        internal const int TrainerSlots = 0x5DC;
        internal const uint GoalkeepingCoachList = 0x00BE1818;   // entries like the trainers', numbers 1-100
        internal const int GoalkeepingCoachSlots = 101;
        internal const int CoachCompetence = 0x04;    // byte, 0-15
        internal const int CoachReputation = 0x06;    // byte, 0-6
        internal const int CoachContractYears = 0x0C; // byte, years left, 1-5 while employed
        internal const int CoachSalary = 0x10;        // dword, DM per year
        internal const uint ManagerClubCountry = 0x01B99606;  // word
        internal const uint ManagerClubNumber = 0x01B99608;   // word, number within the country
        internal const uint ManagerSalary = 0x01B99638;       // dword, DM per year; first field of the contract
        // The contract: 0x20 bytes from ManagerSalary, see ContractOffset.
        internal const uint ManagerData = 0x00A62578;         // CDatenMitspieler of manager 1, ManagerDataStride bytes per manager
        internal const int ManagerDataContract = 0x17C;       // see ManagerDataMap
        internal const int ContractSize = 0x20;
        internal const uint ManagerPrivateMoney = 0x01B99680; // dword, DM
        internal const uint ManagerMediaPopularity = 0x01B99622;  // byte 0-100 (Beliebtheit bei den Medien)
        internal const uint ManagerPublicPopularity = 0x01B99623; // byte 0-100 (in der Öffentlichkeit)
        internal const uint ManagerFanPopularity = 0x01B99624;    // byte 0-100, base of the fans' view (FUN_006A5A7D)
        // Manager level and competencies (page "Aktuelle Managerfähigkeiten", FUN_0048A7CD): the level in force is
        // the stored one plus bonuses for the flags (FUN_006A61E5) and picks a row of the competency table, a word
        // per competency (Tables.Competencies). The fans see their base weighted by the row's charisma
        // (FUN_006A5A7D): (charisma * 4 + 80) percent.
        internal const uint ManagerLevel = 0x01B9960B;            // byte
        internal const uint ManagerLevelFlags = 0x01B9ADC1;
        internal const uint ManagerCompetencies = 0x01B9ADE2;     // ManagerLevels rows of ManagerCompetencyRow bytes
        internal const int ManagerCompetencyRow = 0xE;
        internal const int ManagerLevels = 16;
        internal const int ManagerCharisma = 5;                   // column of "Ausstrahlung"
        internal const uint ManagerYears = 0x01B99620;            // word, "Managerjahre" on the career page (FUN_00582203)
        internal const uint ManagerNerves = 0x01B9961A;           // word 0-100, "Nervenkostüm"; starts at 100 (FUN_006A3B61), daily changes in FUN_006AF8FD
        internal const int ManagerDataBirthday = 0x4E;           // in the managers' data only (FUN_006A54FA): day, month, word year
        internal const uint ManagerBoardTrust = 0x01B99684;       // word, base of the board's trust; the game adds the next 4 bytes (FUN_007701B2)
        internal const uint OwnClubLicence = 0x00A6C0B8;      // ClubCopyLicence of the own club's copy
        internal const uint SeasonStartMoney = 0x00A6C1C8;    // ClubCopySeasonStartMoney of the own club's copy (slot 0, fixed at 0x00A6BFB8)
        internal const uint OwnClubMood = 0x00A6C056;         // ClubCopyMood of the own club's copy
        internal const uint OwnClubRespect = 0x00A6C04A;      // ClubCopyRespect of the own club's copy
        internal const uint OwnClubDismissManager = 0x00A6C048; // ClubCopyDismissManager of the own club's copy
        internal const uint OwnClubDismissTrainer = 0x00A6C049; // ClubCopyDismissTrainer of the own club's copy

        // --- Calendar: current date = Calendar[CalendarBase] = (year, day of year).
        internal const uint BaseYear = 0x00B5CBCA;            // word, contract years are stored relative to it
        internal const uint DayCounter = 0x00B5CBD4;          // word, days since the season start
        internal const uint CalendarBase = 0x00B5CBE0;        // word, the current day's number in the calendar (moves with DayCounter)
        internal const uint Calendar = 0x00B1F874;            // (word year, word day of year) per day
    }

    /// <summary>
    /// Offsets inside a manager's contract (manager object +0x50), in the order of the career score's
    /// contract page (texts 3168-3176).
    /// </summary>
    internal static class ContractOffset
    {
        internal const int Salary = 0x00;        // dword, DM per year (Festgehalt)
        internal const int PointBonus = 0x04;    // dword, DM per point
        internal const int CupBonus = 0x08;      // dword, DM per cup round
        internal const int TitleBonus = 0x0C;    // dword, DM per title or promotion
        internal const int GoalBonus = 0x10;     // dword, DM when the season goal is reached (FUN_0062292A)
        // 0x14: word, meaning unknown; compared with the level the club reached for the bonus (FUN_0062292A). Not the
        // season goal the career score shows, which hasn't been found yet.
        internal const int Years = 0x16;         // word, seasons left; the season change counts it down (FUN_00624AD4)
        internal const int ClubOption = 0x18;    // byte, club option to extend (Option Verein auf Verlängerung), seen on the career score
        internal const int ExitClause = 0x1C;    // byte, may leave on an offer while the contract runs (FUN_00442F85)
    }

    /// <summary>
    /// Stadiums (FUN_00638335): clubs below the club index in StadiumOtherFirst have a CDatenStadionStadt
    /// (up to three stadiums, the first is the current one), the others a CDatenStadion. Both hold the
    /// stadium itself (StadiumOffset) at +0x20; the game copies it out only while it shows or plays in it.
    /// </summary>
    internal static class StadiumAddress
    {
        internal const uint CityStadiums = 0x01A48138;     // CDatenStadionStadt, by club index
        internal const int CityStadiumSize = 0x290;
        internal const uint OtherStadiums = 0x01A3AF38;    // CDatenStadion, by club index - StadiumOtherFirst
        internal const int OtherStadiumSize = 0xF0;
        internal const uint OtherFirst = 0x00AE6304;       // word, first club index with a CDatenStadion
        internal const int Data = 0x20;
        internal const int Tribunes = 4;                   // Haupt-, Gegen-, linke und rechte Tribüne
        internal const int Size = 0xD0;

        // The game's stadium page copies the club's stadiums when it opens and writes them back when it is
        // left (FUN_0057CC42, FUN_0057DE04); the shown one goes into its slot first.
        internal const uint PageHolder = 0x01C6BF4C;       // pointer to the object holding the current page
        internal const int CurrentPage = 0x42F8;
        internal const uint PageVtable = 0x0082891C;       // the stadium page
        internal const int PageClubCopy = 0x3758;          // pointer to the club's working copy
        internal const int PageSlot = 0x492C;              // word, slot of the shown stadium
        internal const int PageSlots = 0x4930;             // three stadiums of Size bytes, the first the current one
        internal const int PageShown = 0x4BA0;             // the shown stadium
    }

    /// <summary>
    /// The game's own transfer code, which TransferInjector's stub calls at the daily processing as the
    /// computer clubs' transfers do (FUN_0076D021). Every function is cdecl.
    /// </summary>
    internal static class TransferCode
    {
        internal static readonly uint[] MarketCallSites = { 0x00650285, 0x00650426 };   // CALL rel32 in the daily processing FUN_0064F981
        internal const uint Market = 0x0076CB3E;        // the day's transfer market (day)
        internal const uint FetchPlayer = 0x00636459;   // (player number) -> working copy
        internal const uint ReleasePlayer = 0x006364CF; // (working copy)
        internal const uint FetchClub = 0x0063DD1C;     // (country, number in it, 0xFFFF) -> working copy
        internal const uint ReleaseClub = 0x0063DF96;   // (working copy)
        internal const uint BuildContract = 0x00709FB6; // (&contract, player, new club): the new club's offer
        internal const uint Move = 0x0070CA69;          // (player, new club, old club, fee in DM, &contract, immediate)
        internal const int ContractSize = 0x14;         // zeroed like the game's constructor does
        internal const int ContractYears = 0x0C;        // byte; the game raises it to at least 2
        internal const int SquadCount = 0xE2;           // club working copy: word
        internal const int Squad = 0xB50;               // club working copy: pointer per player to its working copy, number first
        internal const int SquadCapacity = 35;          // the game's own limit for adding a player (0x23)
    }

    /// <summary>
    /// The game's own code for a manager who takes a job at another club right away (FUN_006695C8, the immediate
    /// branch of an accepted offer), which ManagerMove's stub calls at the daily processing. All cdecl unless noted.
    /// </summary>
    internal static class ManagerMoveCode
    {
        internal static readonly uint[] OfferCallSites = { 0x00650275, 0x00650416 };   // CALL rel32 of the job offers in the daily processing FUN_0064F981
        internal const uint Offers = 0x006695C8;        // the day's accepted job offers (day)
        internal const uint FetchManager = 0x006A426B;  // (manager number 1-4) -> manager object
        internal const uint StoreManager = 0x006A4917;  // (manager object): write back and release
        internal const uint ReleaseManager = 0x006A4F9E; // (manager object): release without writing back
        internal const uint BuildOffer = 0x007565F9;    // (manager object, &offer): contract and season goal the club offers
        internal const uint Resign = 0x006DA1CF;        // (manager object): leaves the current club (news, career, old club to the computer)
        internal const uint ClearCoaches = 0x005E073C;  // (club working copy, 1): the club's computer coaches go
        internal const uint TakeOver = 0x006FD390;      // (manager number, 3 = manager and coach, country, number in it)
        internal const uint CopyContract = 0x0075638C;  // (&manager contract, &offer contract, 0)
        internal const uint ClearRequest = 0x006A6370;  // thiscall (manager object; 0), callee cleans up
        internal const int ManagerNumber = 0x1A;        // manager object: word
        internal const int ManagerCountry = 0x1E;       // manager object: word, club country (0 = none)
        internal const int ManagerClub = 0x20;          // manager object: word, number in the country
        internal const int ManagerMovePending = 0x46;   // manager object: byte, country of a move booked for the season start
        internal const int ManagerContract = 0x50;      // manager object: contract
        internal const int ClubHuman = 0x8A;            // club working copy: byte, number of the human manager (0 = computer)
        internal const int ClubSeasonGoal = 0x10D;      // club working copy: byte
        internal const int OfferSize = 0xEC;            // offer: +0 byte country, +2 word club, +4 contract, +0x26 season goal,
        internal const int OfferContract = 0x04;        //        +0x2E word 0 = right away, +0x30 word 3
        internal const int OfferSeasonGoal = 0x26;
        internal const int OfferWhen = 0x2E;
        internal const int OfferKind = 0x30;
        internal const uint CountryKinds = 0x00AE61AE;  // byte per country: 1 = its leagues are played
        internal const int ClubLeague = 0x12E;          // club record: byte, league level (10 = in no league)
        internal const int ClubParent = 0x872;          // club record: byte, the club an amateur team belongs to, 255 = none
    }

    /// <summary>
    /// The game's weekly job offers to human managers (FUN_007553A0 at the change of week): right before it, FUN_0074F3DA
    /// rebuilds per manager a list of up to three interested clubs for offers starting right away and one for offers
    /// starting with the new season; the offers come from the first two entries. JobOffer's stub adds the chosen club.
    /// </summary>
    internal static class JobOfferCode
    {
        internal const uint OfferCallSite = 0x006DA67E;  // CALL FUN_007553A0 in the change of week (FUN_006DA3A9 case 1)
        internal const uint Offers = 0x007553A0;        // the week's job offers ()
        internal const uint NowList = 0x00A3B218;       // interested clubs, offers right away: +0 word count per manager (1-4),
        internal const uint SeasonList = 0x00A3B1C8;    //   +8 + (manager-1) * 0x12 entries of 6 bytes: byte country, word club at +2, word 3 at +4
        internal const int ListEntries = 8;
        internal const int ListStride = 0x12;
        internal const int EntrySize = 6;
        internal const int MaxEntries = 3;
        internal const uint Appointments = 0x01BA0438;  // offers the game has fixed for a day (FUN_006695C8)
        internal const uint HasAppointment = 0x006A8A4B; // thiscall (Appointments; manager): one in the next 7 days, ret 4
    }

    /// <summary>
    /// The season end's random choices that LeagueWishes steers: who rises from below (FUN_006AF7A5 per country, the
    /// candidates shuffled with FUN_00675630) and the final tables of the countries without played leagues (points
    /// from FUN_0068127B, sorted by FUN_00422B88(0)).
    /// </summary>
    internal static class LeagueCode
    {
        internal const int Germany = 14;
        internal const uint Shuffle = 0x00675630;       // (count, &permutation of words): random order of the candidates
        internal const uint GermanyNorthSite = 0x006AEFB0; // CALL Shuffle in FUN_006AE26F (Germany as main country), north candidates
        internal const uint GermanySouthSite = 0x006AF042; // the same for the south
        internal const int GermanyNorthList = -0x3EE0;  // [ebp+]: byte per candidate, number in the country
        internal const int GermanySouthList = -0x4108;
        internal const uint GenericSite = 0x006B2424;   // CALL Shuffle in FUN_006B2212 (every other country), country = word [ebp+8]
        internal const int GenericList = -0x440;        // [ebp+]: word per candidate
        internal const int Spain = 63;
        internal const uint SpainSideSite = 0x006B211B; // CALL Shuffle in FUN_006B1F12 (Spain as a side country)
        internal const int SpainSideList = -0x1598;     // [ebp+]: word per candidate
        // Spain as main country (FUN_006B122E) draws three of the clubs below its two leagues for the second one.
        internal const uint Pick = 0x00675698;          // (count to pick, count, &picks of words): distinct random indices
        internal const uint SpainMainSite = 0x006B188C; // CALL Pick(3, count, &picks) in FUN_006B122E
        internal const int SpainMainList = -0x438;      // [ebp+]: word per candidate
        internal const uint FinalTables = 0x00422B88;   // the final tables of the countries without played leagues (first season: 1)
        internal const uint FinalTablesSite = 0x006B2E98; // CALL FinalTables(0) in the season end FUN_006B2E88
        internal const uint MainCountry = 0x00B5CBB0;   // word
        internal const uint SideCountryCount = 0x00B5CBAE; // word
        internal const uint SideCountries = 0x00B5CBB4; // word each
        internal const uint LeagueCounts = 0x00AE60C4;  // word per country: number of leagues
        internal const uint FirstLeague = 0x00AE5FDA;   // word per country: index of its first league
        internal const uint ClubCounts = 0x00AE5E06;    // word per country: number of its clubs
        internal const uint Leagues = 0x01A09D98;       // league records, LeagueSize each: +0 word count, +0x22 word club numbers
        internal const int LeagueSize = 0x1A88;
        internal const int LeagueClubs = 0x22;
        internal const int ClubRegion = 0x924;          // club record: bit 1 = south (FUN_0063E80B)
        internal const uint SimpleTables = 0x00B9F918;  // per country 0xC bytes: word country, word rounds played, 8 bytes points
        internal const int SimpleTableSize = 0x0C;
        internal const int SimpleTableRounds = 0x02;
        internal const int SimpleTablePoints = 0x04;
        internal const int SimpleTableClubs = 8;
        internal const int SimpleTableRoundsPerSeason = 34;  // rounds on season days 48 to 321 (table 0x00891A90)
        internal const uint EuropeanPlaces = 0x00AE5B38; // byte per country
        internal const int CountryCount = 117;
    }

    /// <summary>The cup competitions and the calls that fill their finals, which CupWishes redirects.</summary>
    internal static class CupCode
    {
        // A team in a match: byte country, byte league, word club number. A match (0xE bytes) starts with its two teams.
        internal const int TeamSize = 4;
        internal const int MatchSize = 0x0E;

        // --- Cups of the countries whose leagues are played (CNatPokal), one object each; object 5 is the English league cup.
        internal const uint CountryIndex = 0x00AE5C97;    // byte per country: its cup's object
        internal const uint Cups = 0x01BA5390;
        internal const int CupSize = 0x698;
        internal const int CupCount = 5;
        internal const int CupCountry = 0x20;             // word
        internal const int CupFormat = 0x24;              // word, 0-3
        internal const int CupRound = 0x28;               // word, FinalRound once the final's teams are set
        internal const int CupMatches = 0x2C;
        internal const int FinalRound = 6;
        internal const uint FinalMatch = 0x008A5E70;      // dword per format (FormatSize apart): index of the final's match
        internal const int FormatSize = 0x80;
        internal const uint Draw = 0x00411935;            // cdecl (matches, teams, mode): pairs a round's teams at random
        internal const uint DrawSite = 0x006D10F6;        // CALL Draw in FUN_006D0ED0 (the winners move up a round)
        internal const int InCupFlag = 0x8000;            // club flags

        // --- European cups: both finals are filled on season day FinalsDay.
        internal const uint SeasonDay = 0x00B5CBD4;       // word
        internal const int FinalsDay = 297;
        internal const uint ChampionsLeagueFinal = 0x008E9B14; // match
        internal const uint Winner = 0x00422A7C;          // cdecl (match, &team): copies the winner
        internal const uint ChampionsLeagueSite = 0x0041D37A; // CALL Winner in FUN_0041C6A9 for the final's second team
        internal const uint UefaFinal = 0x008E91D0;       // match
        internal const uint UefaDraw = 0x00411217;        // cdecl (matches, word teams, word mode)
        internal const uint UefaSite = 0x00420124;        // CALL UefaDraw in FUN_0041FD7E (the winners move up a round)
        internal const int InUefaFlag = 0x4000;           // club flags
        internal const uint SetFlags = 0x0063E0D1;        // cdecl (country, club, set, clear): of clubs in played leagues
        internal const uint NewRound = 0x0063F74A;        // cdecl (&team): what the game resets for a club that moves up

        // --- Cup winners of the countries with a simple table.
        internal const uint FinalTablesSite = 0x0041AC82; // CALL LeagueCode.FinalTables in FUN_0041AC69 (European places; season end: 0)
        internal const uint CupWinners = 0x008E83C6;      // byte per country, CupWinnerSize apart: club number
        internal const int CupWinnerSize = 0x0C;
    }

    /// <summary>The game's clock, which GameSpeed redirects: the timeGetTime import slots and how activesim.dll is recognised.</summary>
    internal static class SpeedCode
    {
        internal const uint TimeSlot = 0x0080D7A0;         // anstoss3.exe: import slot WINMM!timeGetTime
        internal const uint EngineImport = 0x0080D7B8;     // anstoss3.exe: import slot activesim!CGameCalc::SetCalcTime, lies inside activesim.dll
        internal const uint EngineTimeSlot = 0x0009D3A8;   // activesim.dll: import slot WINMM!timeGetTime (relative to its base)
        internal const uint EngineTimeStamp = 976197479;   // activesim.dll: link time stamp in its PE header
        internal const uint EngineImageSize = 0x0017D000;  // activesim.dll: image size in its PE header
    }

    /// <summary>Offsets in a stadium (0xD0 bytes), see the database import FUN_0068BCCB; checked on the stadium page.</summary>
    internal static class StadiumOffset
    {
        internal const int Name = 0x02;           // char[30]
        internal const int City = 0x20;           // char[24]
        internal const int NameSize = 30;
        internal const int CitySize = 21;         // the database allows 20 characters
        internal const int Capacity = 0x38;       // dword, sum of all places; the stadium page adds them up itself
        internal const int Capacity2 = 0x3C;      // dword, the same sum as imported
        internal const int Vip = 0x40;            // word per tribune
        internal const int Standing = 0x48;       // word per tribune
        internal const int Seats = 0x50;          // word per tribune
        internal const int Condition = 0x58;      // byte per tribune, Tables.StadiumConditions level * 5
        internal const int TribuneBits = 0x60;    // word: bits 0-3 roof, 4-7 running track, 8-11 heaters, one per tribune
        internal const int Comfort = 0x64;        // word, see StadiumComfort
        internal const int Scoreboard = 0x66;     // byte, Tables.Scoreboards
    }

    /// <summary>Bits of the stadium's comfort word (getters FUN_00718489 and following, used by the stadium page).</summary>
    internal static class StadiumComfort
    {
        internal const int Floodlight = 0x040;
        internal const int UndersoilHeating = 0x080;
        internal const int LuxuryBoxes = 0x100;
        internal const int SeatCushions = 0x200;
        internal const int HeatedSeats = 0x400;
        internal const int RetractablePitch = 0x800;
    }

    /// <summary>
    /// A season statistic of a player: one byte in the record and in the working copy (FUN_00637177), of
    /// which <see cref="Mask"/> holds the value; the other bits are game state.
    /// </summary>
    internal sealed class SeasonStat
    {
        private SeasonStat(string caption, int record, int compact, int mask = 0xFF, bool marker = false)
        {
            this.Caption = caption;
            this.Record = record;
            this.Compact = compact;
            this.Mask = mask;
            this.marker = marker;
        }

        // The byte is a reason rather than a count: any value means 1.
        private readonly bool marker;

        /// <summary>Caption as on the player info's season page.</summary>
        internal string Caption { get; }
        /// <summary>Offset in the record.</summary>
        internal int Record { get; }
        /// <summary>Offset in the working copy, -1 if only the record has it (the game reads those there directly).</summary>
        internal int Compact { get; }
        /// <summary>Bits of the byte that hold the value.</summary>
        internal int Mask { get; }
        /// <summary>The highest value the trainer offers.</summary>
        internal int Maximum => this.marker ? 1 : this.Mask;

        /// <summary>The value shown for the byte <paramref name="raw"/>.</summary>
        internal int Value(int raw) => this.marker ? (raw != 0 ? 1 : 0) : raw & this.Mask;

        /// <summary>
        /// The byte <paramref name="raw"/> with <paramref name="value"/> put in; bits outside the value stay. A
        /// marker set anew gets the reason "yellow cards", one that is set already keeps its reason.
        /// </summary>
        internal int WithValue(int raw, int value) =>
            !this.marker ? raw & ~this.Mask | value : value == 0 ? 0 : raw != 0 ? raw : CupBanYellowCards;

        private const int CupBanYellowCards = 0x20;

        /// <summary>
        /// Cup ban: the reason of a ban for the next cup match, 0x20 yellow cards or 0x40 a yellow-red card, set after a
        /// cup match (FUN_00744DE9). The cup lineup leaves such a player out (FUN_0062F66D) and the next cup match
        /// clears it (FUN_00744F69); the low bits are a count the game only reads for a news item (FUN_0065CF8D).
        /// </summary>
        internal static readonly SeasonStat CupBan = new SeasonStat("Sperre Pokal (Spiele)", 0x234, 0x38, marker: true);

        /// <summary>
        /// League ban in matches: bits 0-4 the matches left, bit 7 while the verdict on a red card is pending (the
        /// player may play then). A card sets it with its reason (FUN_00744BCE), each league match counts it down and
        /// at 0 the game clears it together with reason and end day (FUN_00744EC1).
        /// </summary>
        internal static readonly SeasonStat LeagueBan = new SeasonStat("Sperre Liga (Spiele)", 0x22F, 0x35, 0x1F);

        /// <summary>The season page's values (FUN_00560D30), in its order.</summary>
        internal static readonly SeasonStat[] All =
        {
            new SeasonStat("Tore", 0x23C, 0x3E),
            new SeasonStat("Vorlagen", 0x247, 0x48),
            new SeasonStat("Pokaltore", 0x23D, 0x3F),
            new SeasonStat("EP-Tore", 0x23E, 0x40),
            new SeasonStat("Elfmeter geschossen", 0x24B, 0x4C),
            new SeasonStat("Elfmeter verwandelt", 0x24C, 0x4D),
            new SeasonStat("Freistöße geschossen", 0x24D, 0x4E),
            new SeasonStat("Freistöße verwandelt", 0x24E, 0x4F),
            new SeasonStat("Jokertore", 0x248, 0x49),
            new SeasonStat("Jokereinsätze", 0x254, 0x55),
            new SeasonStat("Eigentore", 0x246, 0x47),
            new SeasonStat("Einsätze", 0x253, 0x54),
            new SeasonStat("Elf des Tages", 0x268, 0x63),
            new SeasonStat("Länderspiele", 0x266, 0x61),
            new SeasonStat("Gelb Liga", 0x22C, 0x32),
            new SeasonStat("Gelb Pokal", 0x231, 0x37),
            new SeasonStat("Gelb EP", 0x235, 0x39),
            new SeasonStat("Gelb-Rot Liga", 0x22E, 0x34),
            new SeasonStat("Gelb-Rot Pokal", 0x233, -1),
            new SeasonStat("Gelb-Rot EP", 0x237, -1),
            new SeasonStat("Rot Liga", 0x22D, 0x33),
            new SeasonStat("Rot Pokal", 0x232, -1),
            new SeasonStat("Rot EP", 0x236, -1),
            new SeasonStat("Sperre (Wochen)", 0x22A, -1),
            LeagueBan,
            CupBan,
            new SeasonStat("Sperre EP (Spiele)", 0x238, 0x3A, 0x1F),
        };
    }

    /// <summary>Offsets inside a CDatenSpieler record (0x354 bytes).</summary>
    internal static class RecordOffset
    {
        internal const int Used = 0x20;           // dword, 0 = empty slot
        // The player's clubs, 0x14 bytes each from +0x20 (so the first one's date is the used marker); each starts with
        // the day the player joined (day, month, word year). The last one is the current club: the game counts the
        // months since its date, up to 60, into the team's Eingespieltheit (FUN_006FF5D5, FUN_0069774B).
        internal const int Stations = 0x20;
        internal const int StationSize = 0x14;
        internal const int StationCount = 0x212;  // word
        internal const int MaxStations = 15;      // the salary follows at +0x150
        // Reason of the league ban (SeasonStat.LeagueBan): 0x80 red card, 0x40 yellow-red card, 0x20 yellow cards, as the
        // season page names it (FUN_00732313); and the day a red card's ban ends (weeks * 7 after the card).
        internal const int LeagueBanReason = 0x230;
        internal const int LeagueBanUntil = 0x1F2;  // word, game day
        // Kind of the first station, byte: 11/10/9 = A-/B-/C-Jugend (as the youth page lists them), 0 and 1 = first team.
        // The current station's byte counts: a promoted youth player gets a new station and keeps the old one.
        internal const int YouthTeam = 0x32;
        internal const int YoungestTeam = 9, OldestTeam = 11;
        // The current club, as the game writes it back from the working copy (FUN_00637177) and lists the squads;
        // the bytes at +0x30 keep an older club after a transfer.
        internal const int ClubCountry = 0x220;
        internal const int ClubNumber = 0x221;
        internal const int Salary = 0x150;        // word, 1000 DM
        internal const int MatchBonus = 0x152;    // word, 100 DM
        internal const int GoalBonus = 0x154;     // word, 100 DM per goal
        internal const int ReleaseClause = 0x156; // word, 10,000 DM; 0 = none
        internal const int ContractEnd = 0x15C;   // word, year
        internal const int ContractFlags = 0x15E; // word, see ContractFlag
        internal const int BirthDay = 0x168;
        internal const int BirthMonth = 0x169;
        internal const int BirthYear = 0x16A;     // word
        internal const int Index = 0x1BC;         // word
        internal const int FirstName = 0x1BE;     // word, name table index
        internal const int LastName = 0x1C0;      // word, name table index
        internal const int ArtistName = 0x1C2;    // word, name table index, 0 = none
        internal const int Skills = 0x1C4;
        internal const int Skills2 = 0x1C6;
        internal const int Traits = 0x1C8;
        internal const int Character = 0x1CA;
        internal const int Condition = 0x1CE;     // word, x100
        internal const int Freshness = 0x1D0;     // word, x100
        internal const int InjuryStart = 0x1D8;   // word
        internal const int InjuryFrom = 0x1DA;    // word
        internal const int InjuryTo = 0x1DC;      // word
        internal const int Groggy = 0x1DE;        // word
        internal const int Health = 0x218;        // word: bits 0-6 one health type (Tables.HealthTypes), higher bits game state
        internal const int Strength = 0x21C;
        internal const int Position = 0x21D;
        internal const int SidePosition1 = 0x21E;
        internal const int SidePosition2 = 0x21F;
        internal const int Talent = 0x222;
        internal const int ShirtNumber = 0x223;
        internal const int Appearance = 0x21A;    // bits 0-2: skin colour, bits 4-7: beard (Tables.Beards)
        internal const int Hair = 0x21B;          // bits 0-3: hair colour, bits 4-7: hair type (Tables.HairColors / HairTypes)
        internal const int Nationality = 0x225;
        internal const int SecondNationality = 0x226; // 0 = none
        internal const int InjuryType = 0x228;
        internal const int InjuryFlag = 0x270;
        internal const int Flags = 0x1B0;         // dword, see CrowdFlag
        internal const int MoreFlags = 0x1B4;     // dword, see MoreFlag
        internal const int Morale = 0x296;
        internal const int FootAndReputation = 0x282; // bits 2-3: strong foot, higher bits see StatusFlag
        internal const int NationalTeam = 0x26F;  // bit 1: retired from the national team (StatusFlag.NationalTeamRetired)
        internal const int FormBase = 0x353;      // signed byte 0..20 (start 10), half of the shown form (FUN_006FF037)
        // Private life (the player info's "Privat" page, FUN_0055F1D8); record only.
        internal const int ChildBirthDates = 0x174; // 4 bytes per child like the birth date (day, month, word year)
        internal const int ChildCount = 0x1F6;    // word, 0-5
        internal const int Relationship = 0x27E;  // bits 0-1 Tables.Relationships, bits 2-4 Tables.RelationshipStates, higher bits game state
        internal const int PartnerName = 0x283;   // byte, index into the first-name list of NameCountry
        internal const int NameCountry = 0x286;   // first-name list for partner and children
        internal const int ChildNames = 0x288;    // one byte per child, like PartnerName
        internal const int Hobby = 0x28D;         // Tables.Hobbies, 0 = none
    }

    /// <summary>Bits of the contract flags (record +0x15E, working copy +0x96), see the player info (FUN_0055A57E).</summary>
    internal static class ContractFlag
    {
        internal const int ValidityMask = 0x0003;   // Tables.ContractValidity
        internal const int PlayerOption = 0x1000;   // Option Spieler auf Verlängerung
        internal const int ClubOption = 0x2000;     // Option Verein auf Verlängerung
        internal const int RegularPlace = 0x4000;   // Stammplatzgarantie
    }

    /// <summary>
    /// Status bits of the editor's "Daten 2" page, as the game imports them from the database
    /// (FUN_0068C903); meanings from the editor help.
    /// </summary>
    internal static class StatusFlag
    {
        // In RecordOffset.FootAndReputation (record only).
        internal const int HomegrownForeigner = 0x10; // Fußballinländer (database: nationality + 0x80)
        internal const int CaptainRetired = 0x40;     // Als Kapitän zurückgetreten
        internal const int NationalPlayer = 0x80;     // Nationalspieler (no naturalisation any more)
        // In RecordOffset.NationalTeam / CompactOffset.NationalTeam.
        internal const int NationalTeamRetired = 0x02; // Aus Nationalmannschaft zurückgetreten
        internal const int OnTransferList = 0x01;      // marks a player of the transfer list (A3Addresses.TransferList)
    }

    /// <summary>Bits of the second flags dword (record +0x1B4); the others are game state.</summary>
    internal static class MoreFlag
    {
        internal const uint HasArtistName = 0x80000000; // database column 15; the game shows the artist name only with it
    }

    /// <summary>
    /// The crowd's current view of a player in the flags dword (record +0x1B0, working copy +0x20).
    /// The game recomputes it from his performance after every match (FUN_00770BAE); the lasting
    /// reputation in the low bits of RecordOffset.FootAndReputation is what the player info shows otherwise.
    /// </summary>
    internal static class CrowdFlag
    {
        internal const uint Hated = 0x400;
        internal const uint Darling = 0x10000;
    }

    /// <summary>Offsets inside the compact working copy (cache entry + 8), see FUN_00637177.</summary>
    internal static class CompactOffset
    {
        internal const int Index = 0x00;
        internal const int Strength = 0x02;
        internal const int Position = 0x03;
        internal const int SidePosition1 = 0x04;
        internal const int SidePosition2 = 0x05;
        internal const int ClubCountry = 0x06;
        internal const int ClubNumber = 0x07;
        internal const int Talent = 0x08;
        internal const int Skills = 0x0C;
        internal const int Skills2 = 0x0E;
        internal const int Traits = 0x10;
        internal const int Character = 0x12;
        internal const int Health = 0x14;
        internal const int Condition = 0x16;
        internal const int Freshness = 0x18;
        internal const int Nationality = 0x24;
        internal const int ShirtNumber = 0x26;
        internal const int LeagueBanReason = 0x36;
        internal const int LeagueBanUntil = 0xC6;
        internal const int InjuryStart = 0x2A;    // word
        internal const int InjuryDays = 0x2C;     // short, days until fit
        internal const int InjuryType = 0x2E;
        internal const int Groggy = 0x2F;
        internal const int Salary = 0x88;
        internal const int MatchBonus = 0x8A;
        internal const int GoalBonus = 0x8C;
        internal const int ReleaseClause = 0x8E;
        internal const int ContractEnd = 0x94;    // byte, year - BaseYear
        internal const int ContractFlags = 0x96;
        internal const int NationalTeam = 0xB3;   // copy of RecordOffset.NationalTeam (FUN_00636638)
        internal const int Flags = 0x20;          // dword, see RecordOffset.Flags
        internal const int Morale = 0xCA;
        internal const int BirthDate = 0xCC;      // dword: day, month, year (word); copy of record +0x168 (FUN_00636638)
    }
}
