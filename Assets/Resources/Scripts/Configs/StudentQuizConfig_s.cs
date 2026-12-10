using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class StudentQuizConfig
    {
        public class FieldMetaInfo
        {
            public string fieldName;
            public string fieldType;
            public int fieldWidth;
            public string fieldRule;
            public bool fieldIndex;
            public FieldMetaInfo(string name, string type, int width = 0, string rule = "", bool index = false)
            {
                fieldName = name;
                fieldType = type;
                fieldWidth = width;
                fieldRule = rule;
                fieldIndex = index;
            }
        }

        public class CellMeta
        {
            public int row;
            public int col;
            public int? foreColor;
            public int? backColor;
            public CellMeta(int row, int col, int? foreColor, int? backColor)
            {
                this.row = row;
                this.col = col;
                this.foreColor = foreColor;
                this.backColor = backColor;
            }
        }

        private static Dictionary<string, FieldMetaInfo> fieldMeta = new Dictionary<string, FieldMetaInfo>()
        {
            {"Id", new FieldMetaInfo("序列", "int", 60)},
            {"Grade", new FieldMetaInfo("年级（小学年级，如2）", "int", 60)},
            {"Category", new FieldMetaInfo("分类（语文/数学/英语/科学/历史）", "string", 0)},
            {"Question", new FieldMetaInfo("题目", "string", 0)},
            {"Option1", new FieldMetaInfo("选项1", "string", 0)},
            {"Option2", new FieldMetaInfo("选项2", "string", 0)},
            {"Option3", new FieldMetaInfo("选项3", "string", 0)},
            {"Option4", new FieldMetaInfo("选项4", "string", 0)},
            {"Answer", new FieldMetaInfo("正确答案（1~4，对应选项1~4）", "int", 60)},
        };

        public static Dictionary<string, FieldMetaInfo> FieldMeta { get { return fieldMeta; } }

        private static List<CellMeta> cellMeta = new List<CellMeta>();
        public static List<CellMeta> CellMetas { get { return cellMeta; } }

        /// <summary>
        ///序列
        /// </summary>
        public int Id;
        /// <summary>
        ///年级（小学年级，如2）
        /// </summary>
        public int Grade;
        /// <summary>
        ///分类（语文/数学/英语/科学/历史）
        /// </summary>
        public string Category;
        /// <summary>
        ///题目
        /// </summary>
        public string Question;
        /// <summary>
        ///选项1
        /// </summary>
        public string Option1;
        /// <summary>
        ///选项2
        /// </summary>
        public string Option2;
        /// <summary>
        ///选项3
        /// </summary>
        public string Option3;
        /// <summary>
        ///选项4
        /// </summary>
        public string Option4;
        /// <summary>
        ///正确答案（1~4，对应选项1~4）
        /// </summary>
        public int Answer;


        public StudentQuizConfig(int Id, int Grade, string Category, string Question, string Option1, string Option2, string Option3, string Option4, int Answer)
        {
            this.Id = Id;
            this.Grade = Grade;
            this.Category = Category;
            this.Question = Question;
            this.Option1 = Option1;
            this.Option2 = Option2;
            this.Option3 = Option3;
            this.Option4 = Option4;
            this.Answer = Answer;
        }

        public StudentQuizConfig() { }

        private static Dictionary<int, StudentQuizConfig> config = new Dictionary<int, StudentQuizConfig>();
        public static Dictionary<int, StudentQuizConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, StudentQuizConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();

            // ---- 科学（小学二~三年级科学常识） ----
            config[1001] = new StudentQuizConfig(1001, 2, "科学", "植物生长需要阳光、水和什么？", "空气", "石头", "铁块", "沙子", 1);
            config[1002] = new StudentQuizConfig(1002, 2, "科学", "水在多少摄氏度时会结冰？", "0℃", "10℃", "50℃", "100℃", 1);
            config[1003] = new StudentQuizConfig(1003, 2, "科学", "彩虹通常有几种颜色？", "3种", "5种", "7种", "9种", 3);
            config[1004] = new StudentQuizConfig(1004, 2, "科学", "太阳从哪个方向升起？", "东方", "西方", "南方", "北方", 1);
            config[1005] = new StudentQuizConfig(1005, 2, "科学", "磁铁能吸引下面哪种物体？", "铁钉", "木块", "塑料尺", "玻璃杯", 1);
            config[1006] = new StudentQuizConfig(1006, 3, "科学", "月亮自己会发光吗？", "会，自己发光", "不会，反射太阳光", "只在晚上发光", "只有满月会发光", 2);
            config[1007] = new StudentQuizConfig(1007, 3, "科学", "人体最大的器官是？", "皮肤", "心脏", "大脑", "胃", 1);
            config[1008] = new StudentQuizConfig(1008, 3, "科学", "下面哪种动物是哺乳动物？", "鲨鱼", "鲸鱼", "金鱼", "鳄鱼", 2);
            config[1009] = new StudentQuizConfig(1009, 2, "科学", "蝴蝶小时候是什么样子？", "毛毛虫", "小鱼", "小鸟", "青蛙", 1);
            config[1010] = new StudentQuizConfig(1010, 2, "科学", "我们呼吸时需要吸入哪种气体？", "氧气", "二氧化碳", "氮气", "氢气", 1);
            config[1011] = new StudentQuizConfig(1011, 3, "科学", "下面哪种材料能导电？", "铜丝", "木筷", "塑料绳", "橡皮", 1);
            config[1012] = new StudentQuizConfig(1012, 2, "科学", "一天有多少小时？", "12小时", "24小时", "30小时", "48小时", 2);
            config[1013] = new StudentQuizConfig(1013, 3, "科学", "地球围绕什么转动？", "太阳", "月亮", "火星", "北极星", 1);
            config[1014] = new StudentQuizConfig(1014, 2, "科学", "冰块放在温暖的杯子里会变成什么？", "水", "牛奶", "空气", "沙子", 1);
            config[1015] = new StudentQuizConfig(1015, 2, "科学", "种子发芽一般需要什么？", "水", "糖果", "玩具", "石头", 1);
            config[1016] = new StudentQuizConfig(1016, 3, "科学", "离地球最近的恒星是哪一颗？", "太阳", "月亮", "北极星", "金星", 1);
            config[1017] = new StudentQuizConfig(1017, 3, "科学", "声音是通过什么传到我们耳朵的？", "空气", "阳光", "磁力", "重力", 1);
            config[1018] = new StudentQuizConfig(1018, 3, "科学", "下面哪种鸟不会飞？", "企鹅", "麻雀", "燕子", "老鹰", 1);
            config[1019] = new StudentQuizConfig(1019, 2, "科学", "雨是从哪里来的？", "云", "河里", "树上", "地下", 1);
            config[1020] = new StudentQuizConfig(1020, 2, "科学", "用放大镜看东西，物体会？", "变大", "变小", "消失", "变成蓝色", 1);

            // ---- 语文（小学二年级） ----
            config[2001] = new StudentQuizConfig(2001, 2, "语文", "“小”的拼音是？", "xiāo", "xiǎo", "xiào", "xáo", 2);
            config[2002] = new StudentQuizConfig(2002, 2, "语文", "“春”的部首是？", "日", "三", "人", "木", 1);
            config[2003] = new StudentQuizConfig(2003, 2, "语文", "下面哪个词是“大”的反义词？", "多", "小", "高", "长", 2);
            config[2004] = new StudentQuizConfig(2004, 2, "语文", "“苹果”的“苹”读音是？", "pín", "píng", "pīng", "pǐng", 2);
            config[2005] = new StudentQuizConfig(2005, 2, "语文", "“我们”的“们”读音是？", "mén", "mēn", "men", "mèn", 3);
            config[2006] = new StudentQuizConfig(2006, 2, "语文", "“弯弯的月儿”中“弯弯”是？", "动词", "叠词", "名词", "数词", 2);
            config[2007] = new StudentQuizConfig(2007, 2, "语文", "“一只小鸟”中的量词是？", "个", "只", "条", "张", 2);
            config[2008] = new StudentQuizConfig(2008, 2, "语文", "“妈妈在做饭”中“做饭”是？", "名词", "动词", "形容词", "量词", 2);
            config[2009] = new StudentQuizConfig(2009, 2, "语文", "“拍”的偏旁是？", "木", "扌", "氵", "口", 2);
            config[2010] = new StudentQuizConfig(2010, 2, "语文", "下面词语书写正确的是？", "朋有", "朋友", "朋佑", "碰友", 2);
            config[2011] = new StudentQuizConfig(2011, 2, "语文", "“花”的拼音是？", "huā", "huá", "huà", "hā", 1);
            config[2012] = new StudentQuizConfig(2012, 2, "语文", "“水”的部首是？", "水", "氵", "木", "火", 1);
            config[2013] = new StudentQuizConfig(2013, 2, "语文", "“他跑得很快”中“很快”是？", "名词", "动词", "形容词", "数词", 3);
            config[2014] = new StudentQuizConfig(2014, 2, "语文", "与“高兴”意思相近的词是？", "伤心", "快乐", "生气", "难过", 2);
            config[2015] = new StudentQuizConfig(2015, 2, "语文", "“太阳”的“阳”读音是？", "yán", "yáng", "yǎng", "yàng", 2);
            config[2016] = new StudentQuizConfig(2016, 2, "语文", "“一本书”中的量词是？", "支", "本", "只", "条", 2);
            config[2017] = new StudentQuizConfig(2017, 2, "语文", "“天”的笔画数是？", "3画", "4画", "5画", "6画", 2);
            config[2018] = new StudentQuizConfig(2018, 2, "语文", "“叶”的部首是？", "木", "口", "十", "叶", 2);
            config[2019] = new StudentQuizConfig(2019, 2, "语文", "“小鸟在树上唱歌”中“唱歌”是？", "名词", "动词", "形容词", "量词", 2);
            config[2020] = new StudentQuizConfig(2020, 2, "语文", "“白”的反义词是？", "红", "黑", "蓝", "绿", 2);

            // ---- 数学（小学二年级） ----
            config[3001] = new StudentQuizConfig(3001, 2, "数学", "35 + 27 = ？", "52", "62", "63", "72", 2);
            config[3002] = new StudentQuizConfig(3002, 2, "数学", "84 - 39 = ？", "45", "44", "55", "35", 1);
            config[3003] = new StudentQuizConfig(3003, 2, "数学", "6 × 7 = ？", "36", "42", "48", "49", 2);
            config[3004] = new StudentQuizConfig(3004, 2, "数学", "56 ÷ 8 = ？", "6", "7", "8", "9", 2);
            config[3005] = new StudentQuizConfig(3005, 2, "数学", "3 × 8 + 10 = ？", "24", "32", "34", "38", 3);
            config[3006] = new StudentQuizConfig(3006, 2, "数学", "100 - 46 = ？", "44", "54", "64", "56", 2);
            config[3007] = new StudentQuizConfig(3007, 2, "数学", "9 × 9 = ？", "72", "81", "89", "99", 2);
            config[3008] = new StudentQuizConfig(3008, 2, "数学", "72 ÷ 9 = ？", "7", "8", "9", "6", 2);
            config[3009] = new StudentQuizConfig(3009, 2, "数学", "1 元 = （ ）角", "10", "100", "5", "20", 1);
            config[3010] = new StudentQuizConfig(3010, 2, "数学", "1 米 = （ ）厘米", "10", "50", "100", "1000", 3);
            config[3011] = new StudentQuizConfig(3011, 2, "数学", "小明有 24 颗糖，平均分给 6 个小朋友，每人几颗？", "3颗", "4颗", "5颗", "6颗", 2);
            config[3012] = new StudentQuizConfig(3012, 2, "数学", "一盒有 8 支笔，5 盒共有多少支？", "13支", "32支", "40支", "45支", 3);
            config[3013] = new StudentQuizConfig(3013, 2, "数学", "45 + 38 = ？", "73", "83", "82", "93", 2);
            config[3014] = new StudentQuizConfig(3014, 2, "数学", "70 - 28 = ？", "42", "48", "38", "52", 1);
            config[3015] = new StudentQuizConfig(3015, 2, "数学", "4 × 6 = ？", "20", "24", "28", "26", 2);
            config[3016] = new StudentQuizConfig(3016, 2, "数学", "36 ÷ 4 = ？", "6", "7", "8", "9", 4);
            config[3017] = new StudentQuizConfig(3017, 2, "数学", "一个角有几条边？", "1条", "2条", "3条", "4条", 2);
            config[3018] = new StudentQuizConfig(3018, 2, "数学", "时针从 12 走到 3，经过几小时？", "2小时", "3小时", "4小时", "12小时", 2);
            config[3019] = new StudentQuizConfig(3019, 2, "数学", "25 + 25 + 25 = ？", "50", "65", "75", "85", 3);
            config[3020] = new StudentQuizConfig(3020, 2, "数学", "8 × 7 - 6 = ？", "48", "50", "56", "62", 2);
            config[3021] = new StudentQuizConfig(3021, 2, "数学", "7 × 8 = ？", "48", "54", "56", "64", 3);
            config[3022] = new StudentQuizConfig(3022, 2, "数学", "63 ÷ 7 = ？", "7", "8", "9", "6", 3);
            config[3023] = new StudentQuizConfig(3023, 2, "数学", "48 + 26 = ？", "64", "72", "74", "84", 3);
            config[3024] = new StudentQuizConfig(3024, 2, "数学", "91 - 37 = ？", "44", "54", "64", "56", 2);
            config[3025] = new StudentQuizConfig(3025, 2, "数学", "5 × 9 = ？", "40", "45", "50", "54", 2);
            config[3026] = new StudentQuizConfig(3026, 2, "数学", "81 ÷ 9 = ？", "7", "8", "9", "6", 3);
            config[3027] = new StudentQuizConfig(3027, 2, "数学", "小明有 5 角钱，买铅笔用了 2 角，还剩几角？", "2角", "3角", "4角", "7角", 2);
            config[3028] = new StudentQuizConfig(3028, 2, "数学", "3 个 8 相加是多少？", "11", "16", "24", "32", 3);
            config[3029] = new StudentQuizConfig(3029, 2, "数学", "一个正方形有几条边？", "2条", "3条", "4条", "5条", 3);
            config[3030] = new StudentQuizConfig(3030, 2, "数学", "100 - 55 = ？", "35", "45", "55", "65", 2);
            config[3031] = new StudentQuizConfig(3031, 2, "数学", "6 × 6 = ？", "30", "36", "42", "46", 2);
            config[3032] = new StudentQuizConfig(3032, 2, "数学", "42 ÷ 6 = ？", "6", "7", "8", "9", 2);
            config[3033] = new StudentQuizConfig(3033, 2, "数学", "29 + 47 = ？", "66", "76", "77", "86", 2);
            config[3034] = new StudentQuizConfig(3034, 2, "数学", "一根绳子长 80 厘米，剪去 35 厘米，还剩多少厘米？", "35厘米", "45厘米", "55厘米", "115厘米", 2);
            config[3035] = new StudentQuizConfig(3035, 2, "数学", "4 × 7 + 8 = ？", "32", "36", "40", "44", 2);
            config[3036] = new StudentQuizConfig(3036, 2, "数学", "72 - 18 = ？", "44", "54", "64", "58", 2);
            config[3037] = new StudentQuizConfig(3037, 2, "数学", "有 18 个苹果，平均放进 3 个篮子，每篮几个？", "5个", "6个", "7个", "9个", 2);
            config[3038] = new StudentQuizConfig(3038, 2, "数学", "2 × 9 = ？", "16", "18", "20", "22", 2);
            config[3039] = new StudentQuizConfig(3039, 2, "数学", "64 ÷ 8 = ？", "6", "7", "8", "9", 3);
            config[3040] = new StudentQuizConfig(3040, 2, "数学", "分针走一圈是多少分钟？", "30分钟", "45分钟", "60分钟", "100分钟", 3);

            // ---- 英语（剑桥英语二级 / Movers 水平） ----
            config[4001] = new StudentQuizConfig(4001, 2, "英语", "What color is the sun?", "Yellow", "Blue", "Green", "Black", 1);
            config[4002] = new StudentQuizConfig(4002, 2, "英语", "How many legs does a cat have?", "Two", "Four", "Six", "Eight", 2);
            config[4003] = new StudentQuizConfig(4003, 2, "英语", "Which one is a fruit?", "Carrot", "Apple", "Bread", "Milk", 2);
            config[4004] = new StudentQuizConfig(4004, 2, "英语", "I ___ a student.", "am", "is", "are", "be", 1);
            config[4005] = new StudentQuizConfig(4005, 2, "英语", "The ball is ___ the box.（球在盒子里）", "in", "on", "under", "behind", 1);
            config[4006] = new StudentQuizConfig(4006, 2, "英语", "What is the opposite of “big”?", "Small", "Tall", "Long", "Fast", 1);
            config[4007] = new StudentQuizConfig(4007, 2, "英语", "Which animal can fly?", "Bird", "Dog", "Fish", "Cat", 1);
            config[4008] = new StudentQuizConfig(4008, 2, "英语", "She ___ playing football.", "am", "is", "are", "be", 2);
            config[4009] = new StudentQuizConfig(4009, 2, "英语", "How many days are there in a week?", "Five", "Six", "Seven", "Ten", 3);
            config[4010] = new StudentQuizConfig(4010, 2, "英语", "Which one do we use to write?", "Pencil", "Cup", "Shoe", "Ball", 1);
            config[4011] = new StudentQuizConfig(4011, 3, "英语", "I like ___ apples.", "eat", "eating", "eats", "ate", 2);
            config[4012] = new StudentQuizConfig(4012, 2, "英语", "Who teaches students at school?", "Teacher", "Doctor", "Driver", "Farmer", 1);
            config[4013] = new StudentQuizConfig(4013, 3, "英语", "One mouse, two ___", "mouses", "mice", "mouse", "meese", 2);
            config[4014] = new StudentQuizConfig(4014, 2, "英语", "There ___ two books on the desk.", "is", "are", "am", "be", 2);
            config[4015] = new StudentQuizConfig(4015, 2, "英语", "Which season comes after winter?", "Spring", "Summer", "Autumn", "Winter", 1);
            config[4016] = new StudentQuizConfig(4016, 2, "英语", "What do we use to see?", "Eyes", "Ears", "Hands", "Feet", 1);
            config[4017] = new StudentQuizConfig(4017, 3, "英语", "Tom is ___ than Jim.（tall）", "tall", "taller", "tallest", "more tall", 2);
            config[4018] = new StudentQuizConfig(4018, 2, "英语", "Which word means “快乐的”？", "Happy", "Sad", "Angry", "Tired", 1);
            config[4019] = new StudentQuizConfig(4019, 2, "英语", "We go to school ___ Monday.", "in", "on", "at", "to", 2);
            config[4020] = new StudentQuizConfig(4020, 2, "英语", "Which one is a vegetable?", "Potato", "Banana", "Cake", "Juice", 1);

            // ---- 历史（春秋 / 三国 / 两晋，参考《如果历史是一群喵》难度） ----
            config[5001] = new StudentQuizConfig(5001, 2, "历史", "春秋时期，齐国国君齐桓公任用谁做宰相，让齐国变强？", "孔子", "管仲", "商鞅", "孙膑", 2);
            config[5002] = new StudentQuizConfig(5002, 2, "历史", "“卧薪尝胆”讲的是哪位国君的故事？", "齐桓公", "楚庄王", "越王勾践", "秦穆公", 3);
            config[5003] = new StudentQuizConfig(5003, 2, "历史", "春秋时期，孔子是哪一学派的创始人？", "儒家", "道家", "法家", "墨家", 1);
            config[5004] = new StudentQuizConfig(5004, 3, "历史", "晋文公“退避三舍”的故事发生在晋国和哪个国家之间？", "秦国", "齐国", "燕国", "楚国", 4);
            config[5005] = new StudentQuizConfig(5005, 3, "历史", "“战国七雄”不包括下面哪个国家？", "齐", "楚", "燕", "吴", 4);
            config[5006] = new StudentQuizConfig(5006, 2, "历史", "三国故事里，刘备、关羽、张飞在哪里结拜为兄弟？", "竹林", "桃园", "花园", "桥边", 2);
            config[5007] = new StudentQuizConfig(5007, 2, "历史", "赤壁之战中，孙刘联军打败了谁？", "袁绍", "董卓", "曹操", "吕布", 3);
            config[5008] = new StudentQuizConfig(5008, 2, "历史", "三国时期，被称为“卧龙”的是谁？", "周瑜", "诸葛亮", "司马懿", "庞统", 2);
            config[5009] = new StudentQuizConfig(5009, 2, "历史", "“三国鼎立”指的是哪三个国家？", "魏、蜀、吴", "齐、楚、燕", "秦、汉、晋", "宋、齐、梁", 1);
            config[5010] = new StudentQuizConfig(5010, 2, "历史", "三国时期，吴国的建立者是谁？", "曹操", "刘备", "周瑜", "孙权", 4);
            config[5011] = new StudentQuizConfig(5011, 3, "历史", "诸葛亮写《出师表》，是写给哪位皇帝看的？", "刘备", "刘禅", "关羽", "张飞", 2);
            config[5012] = new StudentQuizConfig(5012, 2, "历史", "“草船借箭”的故事里，诸葛亮向谁“借”到了箭？", "曹操", "刘备", "孙权", "袁绍", 1);
            config[5013] = new StudentQuizConfig(5013, 2, "历史", "西晋的建立者是谁？", "曹操", "司马懿", "司马炎", "刘备", 3);
            config[5014] = new StudentQuizConfig(5014, 3, "历史", "“两晋”指的是哪两个朝代？", "西汉和东汉", "西晋和东晋", "北宋和南宋", "隋朝和唐朝", 2);
            config[5015] = new StudentQuizConfig(5015, 3, "历史", "淝水之战中，东晋以少胜多打败了哪个政权？", "前秦", "后赵", "北魏", "东吴", 1);
            config[5016] = new StudentQuizConfig(5016, 3, "历史", "淝水之战留下了哪个成语？", "卧薪尝胆", "三顾茅庐", "草木皆兵", "退避三舍", 3);
            config[5017] = new StudentQuizConfig(5017, 2, "历史", "东晋时期，被称为“书圣”的书法家是谁？", "陶渊明", "顾恺之", "祖冲之", "王羲之", 4);
            config[5018] = new StudentQuizConfig(5018, 3, "历史", "王羲之写下的著名书法作品是？", "《出师表》", "《兰亭集序》", "《论语》", "《诗经》", 2);
            config[5019] = new StudentQuizConfig(5019, 2, "历史", "“三顾茅庐”讲的是刘备三次去请谁？", "诸葛亮", "曹操", "孙权", "周瑜", 1);
            config[5020] = new StudentQuizConfig(5020, 3, "历史", "东汉末年，曹操“挟天子以令诸侯”，他挟持的是哪位皇帝？", "汉武帝", "汉高祖", "汉献帝", "汉光武帝", 3);

            // ---- 历史（名将） ----
            config[5021] = new StudentQuizConfig(5021, 2, "历史", "三国名将中，被后人尊为“武圣”、以忠义闻名的是谁？", "张飞", "关羽", "赵云", "马超", 2);
            config[5022] = new StudentQuizConfig(5022, 2, "历史", "在长坂坡七进七出、勇救阿斗的蜀汉名将是？", "关羽", "张飞", "赵云", "黄忠", 3);
            config[5023] = new StudentQuizConfig(5023, 2, "历史", "“人中吕布，马中赤兔”说的是哪位猛将？", "关羽", "吕布", "典韦", "许褚", 2);
            config[5024] = new StudentQuizConfig(5024, 2, "历史", "张飞在长坂桥上一声大喝，吓退了谁的大军？", "孙权", "刘备", "曹操", "袁绍", 3);
            config[5025] = new StudentQuizConfig(5025, 3, "历史", "诸葛亮用“空城计”吓退的魏国统帅是谁？", "司马懿", "曹操", "曹丕", "张辽", 1);
            config[5026] = new StudentQuizConfig(5026, 3, "历史", "在定军山斩杀夏侯渊的蜀汉老将是谁？", "黄忠", "赵云", "马超", "魏延", 1);
            config[5027] = new StudentQuizConfig(5027, 3, "历史", "赤壁之战中，东吴一方指挥火攻的名将是谁？", "鲁肃", "吕蒙", "周瑜", "陆逊", 3);
            config[5028] = new StudentQuizConfig(5028, 2, "历史", "春秋时期，写下《孙子兵法》的名将是？", "孙膑", "孙武", "吴起", "伍子胥", 2);
            config[5029] = new StudentQuizConfig(5029, 2, "历史", "“负荆请罪”故事里，向蔺相如认错的赵国名将是？", "蔺相如", "廉颇", "赵括", "李牧", 2);
            config[5030] = new StudentQuizConfig(5030, 3, "历史", "“纸上谈兵”说的是赵国哪位将领？", "廉颇", "李牧", "赵括", "白起", 3);

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static StudentQuizConfig GetConfig(int id)
        {
            StudentQuizConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表StudentQuizConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, StudentQuizConfig configData)
        {
            config[id] = configData;
        }

        public static void Add(int id, StudentQuizConfig configData)
        {
            if (!config.ContainsKey(id))
            {
                config.Add(id, configData);
            }
        }

        public static void Remove(int id)
        {
            if (config.ContainsKey(id))
            {
                config.Remove(id);
            }
        }
    }
}
