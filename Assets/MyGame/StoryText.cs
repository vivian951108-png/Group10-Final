namespace FpsHorrorKit
{
    /// <summary>
    /// All story text of 迷霧莊園 in one place: intro, objectives, hints, notes and the ending.
    ///
    /// Story: the owner 林振宇 lived alone in the manor. He had schizophrenia (思覺失調症),
    /// stopped his treatment, and heard and saw "它". His wife 淑芬 left, his daughter 曉雨 kept calling.
    /// He took his own life in the basement and nobody knew. 曉雨 hires the player (an investigator)
    /// to find out what happened to her father.
    /// </summary>
    public static class StoryText
    {
        // ---------- Intro (after the video) ----------

        public const string CommissionLetter =
            "調查員先生，您好：\n\n" +
            "我叫林曉雨。我的父親林振宇，一個人住在山上那棟被叫作「迷霧莊園」的老宅裡。\n\n" +
            "這幾年他的狀況一直不好。他說家裡有「東西」，說每天晚上都有人站在他的床邊看著他。\n" +
            "醫生說那是病，可是他不肯再吃藥，也不肯讓任何人進門。\n\n" +
            "從十一月開始，他再也沒有接過我的電話。\n" +
            "警察說，成年人有權利不跟家人聯絡。\n\n" +
            "可是我知道，一定出事了。\n" +
            "請您替我去看看他。拜託了。\n\n" +
            "　　　　　　　　　　　　　　　　　—— 林曉雨";

        public const string ArrivalText =
            "十二月二十四日，深夜。\n\n" +
            "濃霧吞沒了整座山。\n" +
            "莊園的大門沒有上鎖，像是一直在等人進來。\n\n" +
            "你一踏進門，身後的門就重重地關上了。";

        public const string IntroLine1 = "終於進來了，這房子看起來真可怕，真不是人住的。";
        public const string IntroLine2 = "任務一：去一樓的房間看看，找找林先生留下的線索";

        // ---------- Objectives (top-left, under the timer) ----------

        public const string ObjSearch1F = "搜索一樓的房間，尋找林先生的線索";
        public const string ObjGoStudy = "帶著鑰匙，打開二樓的書房";
        public const string ObjFindLight = "先找找照明工具，再去二樓書房";
        public const string ObjStudy = "調查書房，想辦法打開保險箱";
        public const string ObjLightLantern = "停電了：按 1 拿出煤油燈，按 F 點亮";
        public const string ObjOpenLockedRoom = "用保險箱裡的鑰匙，打開一樓上鎖的房間";
        public const string ObjSearchLockedRoom = "調查上鎖的房間";
        public const string ObjBreaker = "到地下室的配電箱，打開總電源";
        public const string ObjExit = "從一樓大門離開莊園";

        // ---------- Hints ----------

        public static readonly string[] FirstKeyHints = { "這是二樓書房的鑰匙。", "屋裡好暗……先找找有沒有能照明的東西" };
        public const string FirstKeyMission = "任務二：一樓搜完之後，帶著鑰匙去二樓書房";
        public const string StudyEnterHint = "這裡是林先生的書房……看看桌上和櫃子上有什麼";

        public static readonly string[] BookHints = { "一本舊筆記本，裡面畫著宅邸的平面圖", "按 I 可以打開物品欄", "按 2 拿出筆記本，再按 F 翻開（A / D 翻頁）" };
        public const string LanternHint = "拿到煤油燈了！需要時按 1 拿出，再按 F 點亮";

        public static readonly string[] SafeOpenedHints = { "喀嚓——保險箱打開了！", "裡面放著一把舊鑰匙，標籤上寫著「一樓」" };
        public const string AfterLightHint = "亮多了……保險箱的鑰匙，應該能打開一樓那間上鎖的房間";
        public const string KillerDoorLocked = "門從外面上了鎖……需要鑰匙";
        public static readonly string[] LockedRoomEnterHints = { "……這裡是什麼地方？", "牆上……寫滿了字" };
        public static readonly string[] FinalJournalHints = { "日記裡夾著一把小鑰匙，上面寫著「配電箱」", "去地下室，把燈打開吧" };
        public static readonly string[] BreakerLockedHints = { "配電箱上掛著一把小鎖，打不開……", "鑰匙也許在一樓那間上鎖的房間裡" };
        public const string BreakerLockedText = "配電箱上了鎖";
        public static readonly string[] PowerRestoredHints = { "燈亮了", "好像有解鎖的聲音!" };
        public const string ThankYouWhisper = "……身後，好像有人輕輕地說了一聲「謝謝」";
        public const string ExitLockedHint = "大門被電子鎖鎖住了……要先恢復電力";

        // ---------- Scares ----------

        public const string WatcherSubtitle = "走廊盡頭……剛剛是不是站著一個人？";
        public const string FootstepsSubtitle = "身後……有腳步聲";
        public const string WallWritingSubtitle = "牆上的字……剛剛還沒有的";
        public const string WhisperSubtitle = "（有人貼在你耳邊說：「把燈……打開……」）";

        // ---------- Notes ----------

        public const string LettersTitle = "門口散落的信件";
        public const string LettersBody =
            "地上散落著十幾封沒有拆開的信，寄件人都是同一個人：林曉雨。\n\n" +
            "最上面那張明信片寫著：\n\n" +
            "「爸，生日快樂。\n" +
            "　你上次說家裡有人一直在看你，我真的很擔心。\n" +
            "　醫生那邊我幫你約好了，十二月一號，拜託一定要去。\n" +
            "　你不接電話也沒關係，回我一封信就好。\n" +
            "　我愛你。」\n\n" +
            "郵戳是十一月二十八日。";

        public const string MedicineTitle = "床頭的藥袋";
        public const string MedicineBody =
            "病患：林振宇\n" +
            "科別：精神科\n" +
            "用法：每日睡前一次\n\n" +
            "藥袋上的日期停在八月。\n" +
            "裡面的藥，一顆都沒有少。\n\n" +
            "袋子背面，有人用原子筆寫著：\n" +
            "「它說，吃了藥就看不見它了。\n" +
            "　所以它不讓我吃。」";

        public const string ClinicTitle = "被揉皺的回診通知單";
        public const string ClinicBody =
            "林振宇 先生 您好：\n\n" +
            "您已連續三次未回診。\n" +
            "思覺失調症需要長期、規律地治療，自行停藥可能使幻聽與妄想加重。\n" +
            "請您盡快與本院聯絡，或請家人陪同就診。\n\n" +
            "通知單的空白處，被人用力寫滿了同一句話：\n\n" +
            "他們也是它派來的。\n他們也是它派來的。\n他們也是它派來的。";

        public const string WifeLetterTitle = "淑芬留下的信";
        public const string WifeLetterBody =
            "振宇：\n\n" +
            "我真的撐不下去了。\n" +
            "你整夜對著空房間說話，把家裡所有的鏡子都蓋起來，\n" +
            "連曉雨回家看你，你都說她是假的，說她是「它」變的。\n\n" +
            "我不是不愛你。我只是太害怕了。\n\n" +
            "求求你，回去看醫生。\n" +
            "等你好起來，我們再一起回家。\n\n" +
            "　　　　　　　　　　　　—— 淑芬　2023 年 3 月";

        public const string MirrorTitle = "蓋住鏡子的黑布上別著一張紙";
        public const string MirrorBody =
            "不要看鏡子。\n\n" +
            "鏡子裡的那個人，\n" +
            "會比你晚一秒才眨眼。\n\n" +
            "我數過了。\n" +
            "每天晚上，它都會晚得更久一點。";

        public const string DrawingTitle = "一張褪色的蠟筆畫";
        public const string DrawingBody =
            "畫上是一棟房子，和三個手牽手的人：爸爸、媽媽，還有小小的曉雨。\n" +
            "右下角歪歪扭扭地寫著：「曉雨　四歲」。\n\n" +
            "可是，有人用黑色蠟筆，在三個人的身後，\n" +
            "多畫了一個高高的、沒有臉的人。\n\n" +
            "旁邊是大人的字跡：\n" +
            "「它一直都在。從我們搬進來的那一天就在。」";

        public const string TallyTitle = "牆上的刻痕";
        public const string TallyBody =
            "配電箱旁邊的牆上，刻著一道又一道的痕跡，像是在數日子。\n" +
            "越到後面，刻得越深。\n\n" +
            "最後一排的旁邊寫著：\n\n" +
            "叩、叩、叩。\n" +
            "我知道是你。\n" +
            "我知道你在裡面。";

        public const string FinalJournalTitle = "林振宇的最後一本日記";
        public const string FinalJournalBody =
            "12 月 20 日\n" +
            "藥已經停了四個月。\n" +
            "醫生說「它」不存在，說那只是我的腦袋生病了。\n" +
            "可是它現在就站在門口。從我寫下第一個字開始，它就一直站在那裡。\n\n" +
            "它說，淑芬離開是因為我。\n" +
            "它說，曉雨不接我電話……不對，是我不接。電話一直響，我不敢接。\n" +
            "我怕我一接起來，它就會順著電話線找到她。\n\n" +
            "所以我把自己鎖在這個房間裡，把牆寫滿。\n" +
            "只要寫滿了，它就進不來。\n\n" +
            "牆已經寫不下了。\n\n" +
            "12 月 21 日\n" +
            "地下室的配電箱裡又在敲了。叩、叩、叩。\n" +
            "它在叫我下去。\n\n" +
            "配電箱的鑰匙我留在這裡。\n" +
            "如果有人來了，請幫我把燈打開。\n" +
            "我不想讓曉雨，在黑暗裡找到我。";

        // ---------- The metal cabinet in the basement ----------

        public const string CabinetOpenText = "按 [E] 打開鐵櫃";
        public const string CabinetStuckHint = "鐵櫃的門好像被什麼東西從裡面頂住了……打不開";
        public const string CabinetSeeBody = "……林先生？！";
        public const string CabinetBodyGone = "……不見了？剛剛他明明就在這裡……";

        // ---------- Ending ----------

        public const string EpilogueDoor =
            "你推開大門，冰冷的霧氣迎面而來。\n\n" +
            "身後的莊園安靜得可怕，\n" +
            "所有的燈，都還亮著。";

        public const string EpilogueReport =
            "【調查報告】\n\n" +
            "隔天清晨，警方在莊園地下室的那個鐵櫃裡，找到了屋主林振宇。\n" +
            "——就是你打開過、卻發現空無一人的那個鐵櫃。\n" +
            "法醫判定，他已經離世將近三天，死因為自殺。\n\n" +
            "他患有思覺失調症多年，今年八月起自行停藥，\n" +
            "獨自一人住在這棟大宅裡。\n\n" +
            "沒有人知道他最後經歷了什麼。\n" +
            "也沒有人知道，他是怎麼一個人撐到最後的。";

        public const string EpilogueDaughter =
            "你把那本日記交給了林曉雨。\n" +
            "她看著最後一頁，看了很久很久。\n\n" +
            "「爸爸說的『它』……其實根本不存在，對吧？」\n\n" +
            "你點了點頭。\n\n" +
            "可是你沒有告訴她——\n" +
            "那天晚上，走廊盡頭站著的那個人，\n" +
            "直到你離開，都一直看著你。";

        public const string EndTitle = "迷霧莊園";
        public const string EndSubtitle = "— 完 —";
        public const string EndStory =
            "精神疾病不是任何人的錯，它可以被治療。\n" +
            "如果你或身邊的人正承受類似的痛苦，請不要獨自面對。\n" +
            "台灣　安心專線 1925（24 小時）";

        // ---------- Game over ----------

        public const string TimeUpStory = "燈光一盞一盞地熄滅了。\n黑暗中，有什麼東西站在你的身後……\n你永遠留在了迷霧莊園。";
    }
}
