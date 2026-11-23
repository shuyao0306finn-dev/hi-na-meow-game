# 第三张玩家卡改为橘白猫（2026-11-23）

用户确认饼干头像为橘白猫，并要求只改角色名和头像、保留其他卡片内容与动效，从 UI 绑定修改，不从界面截图扣图。

当前表现源为妮妮交接 FishSelectionPage + Normalized/Card2 Spine atlas。旧身份烘焙在一张卡面纹理内，现将旧头像与名字从该来源卡面拆除，保留框、标签、介绍等所有其他像素；新卡面为 SelectionArt/OrangeWhiteCard.png。提供的饼干头像原文件直接复制为 OrangeWhiteAvatar.png，没有重绘或更改透明通道。

FishSelectionPage 新增独立 orangeWhiteAvatar/名字字段，正式页面预制体序列化绑定；头像和名字放在第三张卡原区域，不拦截射线。Card2 材质和 atlas 页名指向新卡面，所有附件坐标/尺寸、动画 JSON、hover/pressed/selected、选择勾和其他三张卡未改。之后替换头像无需重新制作整个卡片。

FishCatChoice 的数字2从 Pink 改名 OrangeWhite，删除玩家选择中的旧粉红身份，不增删枚举数字、不改存档键。顾客甄会烙的头像、身份和订单未修改。当前3D仍待四套模型的骨骼适配与对应确认，这次不声称四模型已接入，也不合入未审核的其他玩法。

本轮检查范围仅第三张卡：原头像文件逐字节相同，旧头像/名字区域外像素完全相同；Unity 2022.3.62f3c1 编译、Windows构建，实机点击第三卡记录 SelectedFishCat=OrangeWhite，显示名橘白猫、头像OrangeWhiteAvatar，选择勾开启，动画selected。画面记录仅存工程外 outputs/本地核对_橘白猫选猫卡，不上传Git。

试玩输出 outputs/厨房试玩_橘白猫选猫卡/Windows/MeowKitchen.exe。本轮未提交/推送。

用户后续要求头像/名字与其他卡大小一致：头像框148×148（原图可见128×128，考虑透明边距后显示约130像素），字号37（可见字形约111×34，与原嵌字109×34相当）；中心位置不变。

用户再次微调：仅“橘白猫”名字字号37→41，文字区域138×56以容纳字形，中心坐标不变。头像和卡片其他元素不变。
