using DG.Tweening;
using NewGameMode.Meme;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Xml;
using UnityEngine;
using UnityEngine.UI;
using static CreatureGenerate.CreatureGenerateData;
using static WorkerSprite.WorkerSpriteSaveData;

namespace NewGameMode
{
    public class MemeManager
    {
        private static MemeManager _instance;
        public static GameObject memeScene = null;
        public static Sprite memeOutlook;
        public static float originScrollY = 0;
        public static float originScrollHeight = 0;
        float nextBuffCountUpdate;

        public int _nextInstanceId = 0;
        /// <summary>
        /// 包含模组在内的所有模因,key是模因id
        /// </summary>
        public Dictionary<int, MemeInfo> all_dic = [];
        /// <summary>
        /// 本局肉鸽目前拥有的模因,key是实例id
        /// </summary>
        public Dictionary<int, MemeModel> current_dic = [];

        /// <summary>
        /// 模因的贴图合集，key是贴图名称。用来在加载模因时传递模因贴图
        /// </summary>
        public Dictionary<string, Sprite> sprite_dic = [];
        public List<MemeInfo> all_list = [];
        /// <summary>
        /// 模因生效顺序由此决定
        /// </summary>
        public List<MemeModel> current_list = [];
        public List<MemeInfo> uninhand_list = [];

        public static MemeManager instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new MemeManager();
                }
                return _instance;
            }
        }
        public static MemeInfo GetMemeInfo(int id)
        {
            if (instance.all_dic.ContainsKey(id))
            {
                return instance.all_dic[id];
            }
            return null;
        }
        /// <summary>
        /// 读取单个xml中的所有模因信息
        /// </summary>
        /// <param name="document"></param>
        /// <returns></returns>
        public static Dictionary<int, MemeInfo> LoadSingleXmlInfo(XmlDocument document)
        {
            Dictionary<int, MemeInfo> dictionary = [];
            IEnumerator enumerator = document.SelectSingleNode("meme_list").SelectNodes("meme").GetEnumerator();

            string memeSprite = "";//用于排查BUG
            int errorNum = 0;
            try
            {
                try
                {
                    while (enumerator.MoveNext())
                    {
                        object obj = enumerator.Current;
                        XmlNode xmlNode = (XmlNode)obj;
                        MemeInfo memeInfo = new MemeInfo();

                        int num = int.Parse(xmlNode.Attributes.GetNamedItem("id").InnerText);
                        memeInfo.id = num;
                        XmlNode xmlNode2 = xmlNode.SelectSingleNode("name");
                        if (xmlNode2 != null)
                        {
                            memeInfo.localizeData.Add("name", xmlNode2.InnerText.Trim()); //名字在xml文件里的标签名（不是标签内容
                        }
                        else
                        {
                            memeInfo.localizeData.Add("name", num + "name");
                        }

                        errorNum++;

                        XmlNode xmlNode4 = xmlNode.SelectSingleNode("desc");
                        if (xmlNode4 != null)
                        {
                            memeInfo.localizeData.Add("desc", xmlNode4.InnerText.Trim()); //描述在xml文件里的标签名（不是标签内容
                        }

                        errorNum++;

                        XmlNode xmlNode5 = xmlNode.SelectSingleNode("special_desc");
                        if (xmlNode5 != null)
                        {
                            memeInfo.localizeData.Add("special_desc", xmlNode5.InnerText.Trim()); //特殊描述在xml文件里的标签名（不是标签内容
                        }

                        errorNum++;

                        XmlNode mediaNode = xmlNode.SelectSingleNode("media");
                        XmlNode spineNode = xmlNode.SelectSingleNode("spine");
                        XmlNode imageNode = xmlNode.SelectSingleNode("image");
                        XmlNode xmlNode60 = xmlNode.SelectSingleNode("sprite");
                        if (mediaNode != null)
                        {
                            string type = mediaNode.Attributes["type"] == null ? "image" : mediaNode.Attributes["type"].InnerText.Trim();
                            string name = mediaNode.Attributes["name"] == null ? mediaNode.InnerText.Trim() : mediaNode.Attributes["name"].InnerText.Trim();
                            memeInfo.media_type = type.Equals("spine", StringComparison.OrdinalIgnoreCase) ? "spine" : "image";
                            memeInfo.media_name = name;
                            memeInfo.sprite_name = memeInfo.media_type == "image" ? name : "";
                        }
                        else if (spineNode != null)
                        {
                            memeInfo.media_type = "spine";
                            memeInfo.media_name = spineNode.InnerText.Trim();
                            memeInfo.sprite_name = "";
                        }
                        else if (imageNode != null || xmlNode60 != null)
                        {
                            var source = imageNode ?? xmlNode60;
                            memeSprite = source.InnerText.Trim();
                            memeInfo.media_type = "image";
                            memeInfo.media_name = source.InnerText.Trim();
                            memeInfo.sprite_name = memeInfo.media_name;
                        }
                        if (memeInfo.media_type == "image" && !string.IsNullOrEmpty(memeInfo.media_name))
                        {
                            Sprite loaded;
                            if (instance.sprite_dic.TryGetValue(memeInfo.media_name, out loaded)) memeInfo.sprite = loaded;
                        }

                        errorNum++;

                        memeInfo.requires = new List<MemeRequire>();
                        if (xmlNode.SelectNodes("require") != null)
                        {
                            IEnumerator enumerator2 = xmlNode.SelectNodes("require").GetEnumerator();
                            try
                            {
                                while (enumerator2.MoveNext())
                                {
                                    object obj2 = enumerator2.Current;
                                    XmlNode xmlNode7 = (XmlNode)obj2;
                                    string innerText2 = xmlNode7.Attributes.GetNamedItem("type").InnerText; //需求的类型

                                    int value = 0;
                                    if (int.TryParse(xmlNode7.InnerText.Trim(), out value))
                                    {
                                        value = int.Parse(xmlNode7.InnerText.Trim());
                                    }


                                    MemeRequire memeRequire = new MemeRequire();
                                    if (innerText2 == "day")
                                    {
                                        memeRequire.type = MemeRequireType.DAY;
                                        memeRequire.value = value;
                                    }
                                    if (innerText2 == "equip")
                                    {
                                        memeRequire.type = MemeRequireType.EQUIP;
                                        memeRequire.value = value;
                                    }
                                    if (innerText2 == "abnormality")
                                    {
                                        memeRequire.type = MemeRequireType.ABNORMALITY;
                                        memeRequire.value = value;
                                    }
                                    if (innerText2 == "meme")
                                    {
                                        memeRequire.type = MemeRequireType.MEME;
                                        memeRequire.value = value;
                                    }
                                    if (innerText2 == "satisfyall")
                                    {
                                        if (xmlNode7.InnerText.Trim() == "true")
                                        {
                                            memeInfo.satisfy_all = true;
                                        }
                                    }

                                    memeInfo.requires.Add(memeRequire);
                                }
                            }
                            finally
                            {
                                IDisposable disposable;
                                if ((disposable = (enumerator2 as IDisposable)) != null)
                                {
                                    disposable.Dispose(); //需要在读取完require这个enumrator后释放它
                                }
                            }
                        }

                        errorNum++;

                        XmlNode xmlNode10 = xmlNode.SelectSingleNode("duplicate");
                        if (xmlNode10 != null)
                        {
                            if (xmlNode10.InnerText.Trim() == "true")
                            {
                                memeInfo.duplicate = true;
                            }
                        }

                        errorNum++;

                        XmlNode xmlNode11 = xmlNode.SelectSingleNode("curse");
                        if (xmlNode11 != null)
                        {
                            if (xmlNode11.InnerText.Trim() == "true")
                            {
                                memeInfo.curse = true;
                            }
                        }

                        errorNum++;

                        XmlNode xmlNode12 = xmlNode.SelectSingleNode("boss");
                        if (xmlNode12 != null)
                        {
                            if (xmlNode12.InnerText.Trim() == "true")
                            {
                                memeInfo.boss = true;
                            }
                        }

                        errorNum++;

                        XmlNode storyNode = xmlNode.SelectSingleNode("story_sp");
                        if (storyNode != null && storyNode.InnerText.Trim() == "true") memeInfo.story_sp = true;

                        errorNum++;

                        XmlNode xmlNode13 = xmlNode.SelectSingleNode("suit");
                        if (xmlNode13 != null)
                        {
                            if (xmlNode13.InnerText.Trim() != null)
                            {
                                memeInfo.suit = int.Parse(xmlNode13.InnerText.Trim());
                            }
                        }

                        errorNum++;

                        XmlNode xmlNode6 = xmlNode.SelectSingleNode("script");
                        if (xmlNode6 != null)
                        {
                            memeInfo.script = xmlNode6.InnerText;
                        }

                        errorNum++;

                        XmlNode xmlNode9 = xmlNode.SelectSingleNode("grade");
                        if (xmlNode9 != null)
                        {
                            if (xmlNode9.InnerText.Trim() != null)
                            {
                                memeInfo.grade = int.Parse(xmlNode9.InnerText.Trim());
                            }
                        }

                        errorNum++;

                        XmlNode xmlNodePrice = xmlNode.SelectSingleNode("price");
                        if (xmlNodePrice != null)
                        {
                            if (xmlNodePrice.InnerText.Trim() != null)
                            {
                                memeInfo.price = int.Parse(xmlNodePrice.InnerText.Trim());
                            }
                        }

                        errorNum++;

                        dictionary.Add(memeInfo.id, memeInfo);
                    }
                }
                finally
                {
                    IDisposable disposable2;
                    if ((disposable2 = (enumerator as IDisposable)) != null)
                    {
                        disposable2.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                File.WriteAllText(Harmony_Patch.path + "/LoadSingleXmlInfoError.txt", "ErrorMeme:" + memeSprite + "ErrorPoint:" + errorNum.ToString() + Environment.NewLine + ex.Message + Environment.NewLine + ex.StackTrace);
            }
            return dictionary;
        }

        /// <summary>
        /// 读取所有xml
        /// </summary>
        public static void LoadAllInfo()
        {
            try
            {
                LobotomyBaseMod.ModDebug.Log("RougeLike Load 1");
                XmlDocument xmlDocument = new XmlDocument();

                /*
                bool flag = !File.Exists(Harmony_Patch.path + "/Meme/txts/BaseMeme.txt");

                string xml = File.ReadAllText(Harmony_Patch.path + "/Meme/txts/BaseMeme.txt");
                xmlDocument.LoadXml(xml);

                //dictionary = LoadSingleXmlInfo(xmlDocument);
                */
                Dictionary<int, MemeInfo> dictionary = [];
                Dictionary<string, Sprite> dictionary2 = [];

                //以上为加载肉鸽自带的模因

                //需要先加载贴图
                foreach (ModInfo modInfo in ((Add_On)Add_On.instance).ModList)
                {
                    ModInfo modInfo2 = (ModInfo)modInfo;
                    DirectoryInfo directoryInfo = EquipmentDataLoader.CheckNamedDir(modInfo2.modpath, "Meme");//在模组里找叫Meme的文件夹


                    bool flag7 = directoryInfo != null && Directory.Exists(directoryInfo.FullName + "/Sprite");//在Meme文件夹里找Sprite
                    if (flag7)
                    {
                        DirectoryInfo directoryInfo2 = new DirectoryInfo(directoryInfo.FullName + "/Sprite");
                        bool flag4 = directoryInfo2.GetFiles().Length != 0;//看这个文件夹是不是空的
                        if (flag4)
                        {
                            //bool flag4 = modInfo2.modid == string.Empty;
                            if (true)//把modid相关的东西注释掉了
                            {
                                foreach (FileInfo fileInfo in directoryInfo2.GetFiles())//遍历Sprite文件夹中的所有文件
                                {
                                    bool flag5 = fileInfo.Name.Contains(".png");
                                    if (flag5)
                                    {
                                        Texture2D tex = new Texture2D(128, 128);
                                        tex.LoadImage(File.ReadAllBytes(fileInfo.FullName));

                                        //写错了，记得改
                                        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, (float)tex.width, (float)tex.height), new Vector2(0.5f, 0.5f));
                                        string name = fileInfo.Name.Split(new char[] { '.' })[0];//按小数点拆分文件名，取第一串字符串
                                        dictionary2[name] = sprite;
                                    }
                                }
                            }
                        }
                    }
                }
                instance.sprite_dic = dictionary2;

                LobotomyBaseMod.ModDebug.Log("RougeLike Load 2");

                //再加载模因本身
                foreach (ModInfo modInfo in ((Add_On)Add_On.instance).ModList)
                {
                    ModInfo modInfo2 = (ModInfo)modInfo;
                    DirectoryInfo directoryInfo = EquipmentDataLoader.CheckNamedDir(modInfo2.modpath, "Meme");//在模组里找叫Meme的文件夹

                    bool flag2 = directoryInfo != null && Directory.Exists(directoryInfo.FullName + "/txts");//在Meme文件夹里找txt
                    if (flag2)
                    {
                        DirectoryInfo directoryInfo2 = new DirectoryInfo(directoryInfo.FullName + "/txts");
                        bool flag3 = directoryInfo2.GetFiles().Length != 0;//看这个txt是不是空的
                        if (flag3)
                        {
                            //bool flag4 = modInfo2.modid == string.Empty;
                            if (true)//把modid相关的东西注释掉了
                            {
                                foreach (FileInfo fileInfo in directoryInfo2.GetFiles())
                                {
                                    bool flag5 = fileInfo.Name.Contains(".txt") || fileInfo.Name.Contains(".xml");
                                    if (flag5)
                                    {
                                        XmlDocument xmlDocument2 = new XmlDocument();
                                        xmlDocument2.LoadXml(File.ReadAllText(fileInfo.FullName));//把txt加载成xml
                                        foreach (KeyValuePair<int, MemeInfo> keyValuePair in LoadSingleXmlInfo(xmlDocument2))
                                        {
                                            //读取xml里的所有模因信息
                                            bool flag6 = dictionary.ContainsKey(keyValuePair.Key);
                                            if (flag6)
                                            {
                                                //如果id重复了，就移除旧的，添加新的
                                                dictionary.Remove(keyValuePair.Key);
                                            }
                                            dictionary.Add(keyValuePair.Key, keyValuePair.Value);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }


                LobotomyBaseMod.ModDebug.Log("RougeLike Load 3");
                instance.all_dic = dictionary;

                foreach (KeyValuePair<int, MemeInfo> kvp in instance.all_dic)
                {
                    Harmony_Patch.logger.Debug("Load All Meme Debug Key: " + kvp.Value.script.ToString());
                }

                foreach (KeyValuePair<int, MemeInfo> pair in instance.all_dic)
                {
                    instance.all_list.Add(pair.Value);
                    instance.uninhand_list.Add(pair.Value);
                }
                LobotomyBaseMod.ModDebug.Log("RougeLike Load 4");
            }
            catch (Exception ex)
            {
                Harmony_Patch.logger.Error(ex);
            }
        }

        static Transform FindNamed(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            foreach (Transform child in root) { var found = FindNamed(child, name); if (found != null) return found; }
            return null;
        }
        static Transform FindNode(Transform root, string path)
        {
            if (root == null) return null;
            var direct = root.Find(path); if (direct != null) return direct;
            return FindNamed(root, path.Split('/').Last());
        }
        static Transform FindMemeDetail(Transform root)
        { return FindNode(root, "WonderandDetail/Detail") ?? FindNamed(root, "MemeDetail") ?? FindNamed(root, "Detail"); }
        static Transform FindMemeList(Transform root)
        { return FindNode(root, "MemeButtons/Buttons") ?? FindNode(root, "MemeButtons/MemeGridScroll/Viewport/Content"); }
        static void SetMemeDetailText(Transform detail, string path, string localizeId)
        {
            var node = FindNode(detail, path); if (node == null) return;
            var localized = node.GetComponent<LocalizeTextLoadScriptWithOutFontLoadScript>();
            if (localized != null) { localized.SetText(localizeId); return; }
            var label = node.GetComponent<Text>(); if (label != null) label.text = LocalizeTextDataModel.instance.GetText(localizeId);
        }

        public GameObject InitMemeButton(MemeModel memeModel)
        {
            if (memeScene == null) return null;
            GameObject memeButton = null;
            int num = 0;
            try
            {
                if (GlobalGameManager.instance.gameMode == Harmony_Patch.rougeLike)
                {
                    Harmony_Patch.LogInfo("InitMemeButtonStart");
                    string name_id;
                    memeModel.metaInfo.localizeData.TryGetValue("name", out name_id);
                    string desc_id;
                    memeModel.metaInfo.localizeData.TryGetValue("desc", out desc_id);
                    string special_desc_id;
                    memeModel.metaInfo.localizeData.TryGetValue("special_desc", out special_desc_id);

                    var buttonPrefab = MemeVisualRuntime.ButtonTemplate(memeScene.transform);
                    if (buttonPrefab == null) throw new IOException("Meme button template with BuffCount missing");
                    memeButton = UnityEngine.Object.Instantiate(buttonPrefab); num++;
                    var listRoot = FindMemeList(memeScene.transform); if (listRoot == null) throw new IOException("Meme list content missing");
                    memeButton.transform.SetParent(listRoot, false); num++;
                    memeButton.transform.localScale = new Vector3(1f, 1f, 1f); num++;

                    //设置按钮本身的文字、音效和移动效果
                    memeButton.transform.Find("Text").gameObject.AddComponent<LocalizeTextLoadScriptWithOutFontLoadScript>().id = name_id;
                    memeButton.transform.Find("Text").gameObject.AddComponent<FontLoadScript>();
                    MemeVisualRuntime.Apply(memeButton.transform, memeModel.metaInfo); num++;
                    MemeVisualRuntime.BindBuffCount(memeButton.transform, memeModel.metaInfo, memeModel);
                    if (memeButton.GetComponent<UnityEngine.UI.Image>().sprite == null) memeButton.GetComponent<UnityEngine.UI.Image>().sprite = MemeManager.memeOutlook;
                    memeButton.AddComponent<MemeButtonMovement>();
                    if (memeButton.GetComponent<StartUIButtonFeedback>() == null) memeButton.AddComponent<StartUIButtonFeedback>();


                    //点击后设置详情
                    var detailNode = FindMemeDetail(memeScene.transform); if (detailNode == null) throw new IOException("Meme detail missing");
                    GameObject detail = detailNode.gameObject; num++;
                    memeButton.GetComponent<UnityEngine.UI.Button>().onClick.RemoveAllListeners();
                    memeButton.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() =>
                    {
                        detail.SetActive(true);
                        detail.transform.localScale = new Vector3(0, 0, 1);
                        detail.transform.DOScale(new Vector3(1, 1, 1), 0.3f).SetEase(Ease.OutExpo).SetUpdate(true);
                        //设置文字
                        SetMemeDetailText(detail.transform, "Name", name_id);
                        SetMemeDetailText(detail.transform, "Desc", desc_id);
                        SetMemeDetailText(detail.transform, "DescScroll/Viewport/Content/DescText", desc_id);
                        SetMemeDetailText(detail.transform, "ScrollSpecialDesc/SpecialDesc", special_desc_id);
                        //设置图片
                        MemeVisualRuntime.Apply(detail.transform, memeModel.metaInfo);
                        S1Flow.Trigger("ui.meme.detail.open", "id=" + memeModel.metaInfo.id + " source=owned-meme recursive=true");

                    }); num++;

                    //按钮和模因互相对应
                    memeButton.AddComponent<MemeButtonData>().memeModel = memeModel; num++;
                    memeButton.SetActive(true); num++;

                    memeModel.button = memeButton; num++;

                    //更新滑动区域
                    RectTransform rect = listRoot as RectTransform;
                    if (current_list.Count / 4f > 3)
                    {
                        //多出来的行数
                        int lines = (int)(Math.Ceiling(current_list.Count / 4f) - 3);
                        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, originScrollY - 120 * lines);
                        rect.sizeDelta = new Vector2(rect.sizeDelta.x, originScrollHeight + 240 * lines);
                    }
                    else
                    {
                        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, originScrollY);
                        rect.sizeDelta = new Vector2(rect.sizeDelta.x, originScrollHeight);
                    }
                    Harmony_Patch.LogInfo("InitMemeButtonEnd");
                }
            }
            catch (Exception e)
            {
                Harmony_Patch.logger.Error(e);
            }

            return memeButton;
        }

        public MemeModel CreateMemeModel(int id)
        {
            return CreateMemeModelInternal(id, true, false);
        }

        public MemeModel CreateMemeModelExact(int id)
        {
            return CreateMemeModelInternal(id, false, false);
        }

        public MemeModel CreateMemeModelForConsole(int id, bool furnaceLocked = false)
        {
            var model = CreateMemeModelInternal(id, false, true);
            if (model != null && furnaceLocked) model.furnaceLocked = true;
            return model;
        }

        MemeModel CreateMemeModelInternal(int id, bool applyDice, bool throwOnError)
        {
            MemeModel memeModel = new MemeModel();

            int num = 0;
            try
            {
                if (applyDice) id = MissingMemeRuntime.ResolveDiceMeme(id);
                foreach (KeyValuePair<int, MemeInfo> pair in instance.all_dic)
                {
                    if (pair.Value.id == id)
                    {
                        memeModel.metaInfo = pair.Value; num++;

                        memeModel.instanceId = instance._nextInstanceId; num++;

                        //Type type = Type.GetType(pair.Value.script); num++;
                        object obj = null; num++;

                        foreach (Assembly assembly in Add_On.instance.AssemList)//获取script字符串所指定的类型
                        {
                            foreach (Type type2 in assembly.GetTypes())
                            {
                                bool flag5 = type2.Name == pair.Value.script;
                                if (flag5)
                                {
                                    obj = Activator.CreateInstance(type2);
                                }
                            }
                        }

                        if (obj is MemeScriptBase)
                        {
                            memeModel.script = (MemeScriptBase)obj; num++;
                        }
                        instance.current_dic.Add(_nextInstanceId, memeModel); num++;
                        instance.current_list.Add(memeModel);
                        instance.uninhand_list.Remove(memeModel.metaInfo);
                        instance._nextInstanceId++; num++;

                        memeModel.script.SetModel(memeModel);
                        memeModel.script.OnGet(); num++;

                        InitMemeButton(memeModel);
                        // 沉默的代价：获得时若收容“一罪与百善”，立即移除该异想体。
                        if (memeModel.metaInfo != null && memeModel.metaInfo.id == SpecialRoute.Silence) RemoveOneSinForSilence();
                        //初始化模因对应的模因按钮

                        break;
                    }
                }

                Harmony_Patch.dayResult[3]++;
            }
            
            catch (Exception ex)
            {
                if (throwOnError || DayLoop.MemeGrantInProgress || ShopManager.MemeGrantInProgress || SpecialRoute.MemeGrantInProgress) throw; // Fail closed on partial OnGet.

                File.WriteAllText(Harmony_Patch.path + "/CreateMemeError.txt", num + Environment.NewLine + ex.Message + Environment.NewLine + ex.StackTrace);
            }
            

            return memeModel;
        }

        static void RemoveOneSinForSilence()
        {
            try
            {
                var manager = CreatureManager.instance;
                if (manager == null) return;
                var oneSin = manager.GetCreatureList().FirstOrDefault(c => c != null && (c.metadataId == 100001 || (c.metaInfo != null && c.metaInfo.id == 100001)));
                if (oneSin == null) return;
                if (!AxiomRuntime.RemoveCreature(oneSin)) { Harmony_Patch.LogWarning("[LobotomyRougeLike] one sin removal failed instance=" + oneSin.instanceId); return; }
                S1Flow.Trigger("meme.11001.onesin_removed", "instance=" + oneSin.instanceId + " metadata=" + oneSin.metadataId);
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] one sin removal failed " + ex); }
        }
        public void RemoveMemeModel(int id)
        {
            var model = current_list.Find(m => m.metaInfo.id == id);
            if (model != null) TryRemoveMemeInstance(model.instanceId);
        }

        public bool TryRemoveMemeInstance(int instanceId)
        {
            int num = 0;
            try
            {
                foreach (MemeModel meme in instance.current_list)
                {
                    if (meme.instanceId == instanceId)
                    {
                        if (!S1Flow.RecordMemeRemoval(instanceId)) return false;
                        instance.current_dic.Remove(meme.instanceId);num++;
                        instance.current_list.Remove(meme); num++;
                        instance.uninhand_list.Add(meme.metaInfo); num++;
                        meme.script.OnRelease(); num++;

                        GameObject.Destroy(meme.button);
                        //更新滑动区域
                        if (memeScene != null)
                        {
                        RectTransform rect = FindMemeList(memeScene.transform) as RectTransform;
                        if (rect == null) throw new IOException("Meme list content missing during removal");
                        if (current_list.Count / 4f > 3)
                        {
                            //多出来的行数
                            int lines = (int)(Math.Ceiling(current_list.Count / 4f) - 3);
                            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, originScrollY - 120 * lines);
                            rect.sizeDelta = new Vector2(rect.sizeDelta.x, originScrollHeight + 240 * lines);
                        }
                        else
                        {
                            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, originScrollY);
                            rect.sizeDelta = new Vector2(rect.sizeDelta.x, originScrollHeight);
                        }
                        }

                        Harmony_Patch.logger.Info("RemoveMemeEnd : " + meme.metaInfo.sprite_name);
                        foreach (MemeModel current_meme in instance.current_list)
                        {
                            Harmony_Patch.logger.Info("CurrentMeme : " + current_meme.metaInfo.sprite_name);
                        }
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Harmony_Patch.logger.Error(ex);
                if (S1Flow.SessionActive) S1Flow.Fail(ex);
                throw;
            }
            return false;
        }

        public void OnGet() //会使所有模因都触发刚入手时的效果！慎用！
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnGet();
            }
        }
        public void OnRelease() //会使所有模因都触发消失时的效果！慎用！
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnRelease();
            }
        }
        public void OnStageStart()
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list.ToArray())
            {
                if (current_list.Contains(meme)) meme.script.OnStageStart();
            }
        }

        public void OnActivateOverload()
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list.ToList())
            {
                meme.script.OnActivateOverload();
            }
        }
        
        public void OnStageRelease()
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnStageRelease();
            }
        }
        

        public void OnPrepareWeapon(UnitModel actor)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnPrepareWeapon(actor);
            }
        }
        public void OnCancelWeapon(UnitModel actor)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnCancelWeapon(actor);
            }
        }
        public void OnAttackStart(UnitModel actor, UnitModel target)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnAttackStart(actor, target);
            }
        }
        public void OnAttackEnd(UnitModel actor, UnitModel target)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnAttackEnd(actor, target);
            }
        }
        public void OnKillTargetWorker(UnitModel actor, UnitModel target)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnKillTargetWorker(actor, target);
            }
        }

        public void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list) meme.script.BeforeCritical(actor, target, dmg);
            bool criticalDispatched = false;
            foreach (MemeModel meme in current_list)
            {
                if (meme.script.IsCriticalDispatcher)
                {
                    if (criticalDispatched) continue;
                    criticalDispatched = true;
                }
                meme.script.OnGiveDamage(actor, target, ref dmg);
            }
            var special = dmg as RougeLikeDamageInfo;
            if (special != null) special.outgoingDispatched = true;
            DamagePresentation.Begin(dmg);
        }

        public void OnGiveDamageAfter(UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            if (!ModeSafety.IsRogue) return;
            try
            {
                foreach (MemeModel meme in current_list)
                {
                    meme.script.OnGiveDamageAfter(actor, target, dmg);
                }
            }
            finally
            {
                DamagePresentation.End();
            }
        }

        public void WorkerTakeDamage(UnitModel actor, UnitModel victim, DamageInfo dmg)
        {
            if (!ModeSafety.IsRogue) return;
            var officerTypes = current_list.FirstOrDefault(m => m.metaInfo.id == 602);
            if (officerTypes != null) officerTypes.script.WorkerTakeDamage(actor, victim, ref dmg);
            foreach (MemeModel meme in current_list)
            {
                if (meme.metaInfo.id == 602) continue;
                meme.script.WorkerTakeDamage(actor, victim, ref dmg);
            }
        }

        public static float LimitBeforeDefense(DamageInfo damage, DefenseInfo defense, UnitModel actor, WorkerModel victim)
        {
            float original = damage.GetDamage();
            try
            {
                if (ModeSafety.IsRogue)
                {
                    float limit = float.PositiveInfinity;
                    foreach (var meme in instance.current_list)
                        limit = Math.Min(limit, meme.script.DamageLimit(actor, victim, original));
                    if (!float.IsPositiveInfinity(limit) && original > 0f && limit <= original)
                    {
                        original = Math.Min(original, Math.Max(0f, limit));
                        MissingMemeRuntime.MarkLimited(victim, original);
                    }
                }
            }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
            var context = MemeDamageContext.Current;
            if (context != null && context.victim == victim) { context.raw = original; context.hasRaw = true; }
            var special = damage as RougeLikeDamageInfo ?? (context != null && context.victim == victim ? context.damage as RougeLikeDamageInfo : null);
            return original * (ModeSafety.IsRogue && special != null && special.realDmg ? 1f : defense.GetMultiplier(damage.type));
        }

        public void OnWorkerTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type)
        {
            if (!ModeSafety.IsRogue) return;
            MemeDamageContext.Record(victim, value);
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnWorkerTakeDamage_After(value, actor, victim, type);
            }
        }

        public void CreatureTakeDamage(UnitModel actor, UnitModel victim, DamageInfo dmg)
        {
            if (!ModeSafety.IsRogue) return;
            var officerTypes = current_list.FirstOrDefault(m => m.metaInfo.id == 602);
            if (officerTypes != null) officerTypes.script.CreatureTakeDamage(actor, victim, ref dmg);
            foreach (MemeModel meme in current_list)
            {
                if (meme.metaInfo.id == 602) continue;
                meme.script.CreatureTakeDamage(actor, victim, ref dmg);
            }
        }

        public void RabbitTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list) meme.script.RabbitTakeDamage(actor, victim, ref dmg);
        }

        public void OnCreatureTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type)
        {
            if (!ModeSafety.IsRogue) return;
            MemeDamageContext.Record(victim, value);
            if (S1Flow.SessionActive && S1Flow.Run != null && S1Flow.Run.attemptInProgress && actor is WorkerModel)
                S1Flow.Run.damage += Math.Max(0, (int)value);
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnCreatureTakeDamage_After(value, actor, victim, type);
            }
        }

        public void OnSpecialDamageResolved(float value, UnitModel actor, UnitModel victim, DamageInfo damage)
        {
            if (!ModeSafety.IsRogue || value <= 0f) return;
            foreach (var meme in current_list) meme.script.OnSpecialDamageResolved(value, actor, victim, damage);
        }

        public void OnRabbitTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type)
        {
            if (!ModeSafety.IsRogue || value <= 0f) return;
            foreach (var meme in current_list) meme.script.OnRabbitTakeDamage_After(value, actor, victim, type);
        }

        public void GetDefense(UnitModel actor)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.GetDefense(actor);
            }
        }

        public void GetDamageFactor()
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.GetDamageFactor();
            }
        }

        public void GetWorkerDamage(WorkerModel actor)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.GetWorkerDamage(actor);
            }
        }

        public void OnFixedUpdate()
        {
            if (!ModeSafety.IsRogue) return;
            bool refreshCounts = Time.unscaledTime >= nextBuffCountUpdate;
            if (refreshCounts) nextBuffCountUpdate = Time.unscaledTime + .25f;
            // ponytail: snapshot allocates once per tick; use a deferred mutation queue if profiling shows pressure.
            foreach (MemeModel meme in current_list.ToArray())
            {
                if (current_list.Contains(meme)) { meme.script.OnFixedUpdate(); if (refreshCounts) meme.script.RefreshBuffCount(); }
            }
        }

        public void GetWorkProbSpecialBonus(UnitModel actor, SkillTypeInfo skill)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.GetWorkProbSpecialBonus(actor, skill);
            }
        }

        public float CreatureWorkProbBonus(CreatureModel creature)
        {
            if (!ModeSafety.IsRogue) return 0f;
            return current_list.Sum(m => m.script.CreatureWorkProbBonus(creature));
        }

        public void OnHeal(bool isMental, float amount)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnHeal(isMental, amount);
            }
        }

        public void OnCreatureSuppressed(CreatureModel creature)
        {
            if (!ModeSafety.IsRogue) return;
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnCreatureSuppressed(creature);
            }
            if (creature != null && creature.state == CreatureState.ESCAPE && S1Flow.Run != null && S1Flow.Run.attemptInProgress)
            {
                object saved;
                var ids = MemeScriptBase.allMemeGameDataDic.TryGetValue(20000006, out saved) ? saved as List<long> : null;
                if (ids == null) MemeScriptBase.allMemeGameDataDic[20000006] = ids = new List<long>();
                if (!ids.Contains(creature.instanceId)) ids.Add(creature.instanceId);
            }
        }

        public void OnWorkerDie(WorkerModel worker)
        {
            if (!ModeSafety.IsRogue) return;
            // OnDie is entered after HP reaches zero; IsDead() is already true at that point.
            if (worker == null || worker.invincible || worker.GetPrivateField<bool>("_isDead")) return;
            if (S1Flow.Run != null && S1Flow.Run.attemptInProgress)
            {
                object deaths;
                MemeScriptBase.allMemeGameDataDic.TryGetValue(20000003, out deaths);
                MemeScriptBase.allMemeGameDataDic[20000003] = (deaths is int ? (int)deaths : 0) + 1;
            }
            var agent = worker as AgentModel;
            if (agent != null && S1Flow.Run != null && S1Flow.Run.attemptInProgress)
            {
                object deaths;
                MemeScriptBase.allMemeGameDataDic.TryGetValue(20000004, out deaths);
                MemeScriptBase.allMemeGameDataDic[20000004] = (deaths is int ? (int)deaths : 0) + 1;
            }
            if (agent != null && agent.primaryStat.hp + agent.primaryStat.mental + agent.primaryStat.work + agent.primaryStat.battle > 450)
            {
                object previous;
                MemeScriptBase.allMemeGameDataDic.TryGetValue(20000000, out previous);
                MemeScriptBase.allMemeGameDataDic[20000000] = (previous is int ? (int)previous : 0) + 1;
            }
            foreach (MemeModel meme in current_list)
            {
                meme.script.OnWorkerDie(worker);
            }
        }

        public bool TryPreventDeath(AgentModel agent)
        {
            if (!ModeSafety.IsRogue || agent == null) return false;
            foreach (var meme in current_list) if (meme.script.TryPreventDeath(agent)) return true;
            return false;
        }

        public bool TryRedirectFatalDamage(UnitModel actor, WorkerModel victim, DamageInfo dmg)
        {
            if (!ModeSafety.IsRogue || victim == null || dmg == null) return false;
            foreach (var meme in current_list.ToArray())
            {
                if (meme == null || meme.script == null) continue;
                if (meme.script.TryRedirectFatalDamage(actor, victim, dmg)) return true;
            }
            return false;
        }

        public int BulletAdder()
        {
            if (!ModeSafety.IsRogue) return 0;
            int num = 0;
            foreach (MemeModel meme in current_list)
            {
                num += meme.script.BulletAdder();
            }
            return num;
        }
        public int MaxEnergyAdder()
        {
            if (!ModeSafety.IsRogue) return 0;
            int num = 0;
            foreach (MemeModel meme in current_list)
            {
                num += meme.script.MaxEnergyAdder();
            }
            return num;
        }
        public float MaxEnergyTimes()
        {
            if (!ModeSafety.IsRogue) return 1f;
            float num = 1f;
            foreach (MemeModel meme in current_list)
            {
                num *= meme.script.MaxEnergyTimes();
            }
            return num;
        }
        public int AgentDamageAdder()
        {
            if (!ModeSafety.IsRogue) return 0;
            int num = 0;
            foreach (MemeModel meme in current_list)
            {
                num += meme.script.AgentDamageAdder();
            }
            return num;
        }
        public float AgentDamageTimes()
        {
            if (!ModeSafety.IsRogue) return 1f;
            float num = 1f;
            foreach (MemeModel meme in current_list)
            {
                num *= meme.script.AgentDamageTimes();
            }
            return num;
        }
        public int OverloadAdder()
        {
            if (!ModeSafety.IsRogue) return 0;
            int num = 0;
            foreach (MemeModel meme in current_list)
            {
                num += meme.script.OverloadAdder();
            }
            return num;
        }
        public float WorkSuccessAdder()
        {
            if (!ModeSafety.IsRogue) return 0f;
            float num = 0f;
            foreach (MemeModel meme in current_list)
            {
                num += meme.script.WorkSuccessAdder();
            }
            return num;
        }
        public float CreatureMaxHPTimes()
        {
            if (!ModeSafety.IsRogue) return 1f;
            float num = 1f;
            foreach (MemeModel meme in current_list)
            {
                num *= meme.script.CreatureMaxHPTimes();
            }
            return num;
        }
        public int CreatureTiredTimeAdder()
        {
            if (!ModeSafety.IsRogue) return 0;
            int num = 0;
            foreach (MemeModel meme in current_list)
            {
                num += meme.script.CreatureTiredTimeAdder();
            }
            return num;
        }
        public float FurnaceBoomAdder()
        {
            if (!ModeSafety.IsRogue) return 0f;
            float num = 0f;
            foreach (MemeModel meme in current_list)
            {
                num += meme.script.FurnaceBoomAdder();
            }
            return num;
        }
        public float UpGrade1RecipeProbAdder()
        {
            if (!ModeSafety.IsRogue) return 0f;
            float num = 0f;
            foreach (MemeModel meme in current_list)
            {
                num += meme.script.UpGrade1RecipeProbAdder();
            }
            return num;
        }
    }
}
