namespace MultiStation.Ui.Desktop.Localization;

/// <summary>
/// 三语翻译表（界面提示、对话框与运行日志部分）：主表在 LocTable.cs，这里补充代码后置用到的文案。
/// </summary>
internal static partial class LocTable
{
    static LocTable()
    {
        AddTh();
        AddEn();
    }

    private static void AddTh()
    {
        var table = Th;
        table[" · 机种 {0}"] = " · รุ่น {0}";
        table[" · 免登录调试"] = " · ดีบักไม่ต้องเข้าสู่ระบบ";
        table[" · 配方 {0}"] = " · สูตร {0}";
        table[" · 请求 0x{0:X3} / 响应 0x{1:X3}"] = " · คำขอ 0x{0:X3} / ตอบกลับ 0x{1:X3}";
        table["[{0:HH:mm:ss}] SN 未输入就扫描壳体码，已报警并清空壳体码"] =
            "[{0:HH:mm:ss}] สแกนรหัสเปลือกก่อนกรอก SN แจ้งเตือนและล้างรหัสเปลือกแล้ว";
        table["[{0:HH:mm:ss}] 报告生成失败：{1}"] = "[{0:HH:mm:ss}] สร้างรายงานไม่สำเร็จ: {1}";
        table["[{0:HH:mm:ss}] 报告已生成：{1}"] = "[{0:HH:mm:ss}] สร้างรายงานแล้ว: {1}";
        table["[{0:HH:mm:ss}] 从机模拟释放失败：{1}"] = "[{0:HH:mm:ss}] ปล่อยการจำลองสเลฟไม่สำเร็จ: {1}";
        table["[{0:HH:mm:ss}] 壳体码 {1} 不匹配任何配方规则，已报警"] =
            "[{0:HH:mm:ss}] รหัสเปลือก {1} ไม่ตรงกับกฎสูตรใดเลย แจ้งเตือนแล้ว";
        table["[{0:HH:mm:ss}] 壳体码识别为 {1}，但测试运行中，未自动切换配方"] =
            "[{0:HH:mm:ss}] รหัสเปลือกระบุเป็น {1} แต่กำลังทดสอบ จึงไม่สลับสูตรอัตโนมัติ";
        table["[{0:HH:mm:ss}] 壳体码识别为 {1}，但未找到对应配方"] =
            "[{0:HH:mm:ss}] รหัสเปลือกระบุเป็น {1} แต่ไม่พบสูตรที่ตรงกัน";
        table["[{0:HH:mm:ss}] 壳体码识别为 {1}，已自动切换配方"] =
            "[{0:HH:mm:ss}] รหัสเปลือกระบุเป็น {1} สลับสูตรอัตโนมัติแล้ว";
        table["[{0:HH:mm:ss}] 壳体码识别为 {1}，自动切换失败：{2}"] =
            "[{0:HH:mm:ss}] รหัสเปลือกระบุเป็น {1} สลับสูตรอัตโนมัติไม่สำเร็จ: {2}";
        table["[{0:HH:mm:ss}] HAL 连续测试开始：共 {1} 轮，沿用当前 SN/壳体码"] =
            "[{0:HH:mm:ss}] เริ่มทดสอบต่อเนื่อง HAL: ทั้งหมด {1} รอบ ใช้ SN/รหัสเปลือกปัจจุบัน";
        table["[{0:HH:mm:ss}] HAL 连续测试已手动停止（已完成 {1}/{2} 轮）"] =
            "[{0:HH:mm:ss}] หยุดทดสอบต่อเนื่อง HAL ด้วยมือแล้ว (ทำเสร็จ {1}/{2} รอบ)";
        table["[{0:HH:mm:ss}] HAL 连续测试结束：共完成 {1}/{2} 轮"] =
            "[{0:HH:mm:ss}] จบการทดสอบต่อเนื่อง HAL: ทำเสร็จ {1}/{2} รอบ";
        table["[{0:HH:mm:ss}] HAL 连续测试：开始第 {1}/{2} 轮"] =
            "[{0:HH:mm:ss}] ทดสอบต่อเนื่อง HAL: เริ่มรอบที่ {1}/{2}";
        table["[{0:HH:mm:ss}] 从机模拟已启动：CH2=主 ECU（0x{1:X}），CH3=CCU（0x{2:X}）"] =
            "[{0:HH:mm:ss}] เริ่มจำลองสเลฟแล้ว: CH2=ECU หลัก (0x{1:X}), CH3=CCU (0x{2:X})";
        table["{0} · 正在释放 CAN"] = "{0} · กำลังปล่อย CAN";
        table["{0} 烧录"] = "เขียนโปรแกรม {0}";
        table["{0} 条"] = "{0} รายการ";
        table["{0} 已停止，其他工位与调度器不受影响"] = "{0} หยุดแล้ว สถานีอื่นและตัวจัดคิวไม่ได้รับผลกระทบ";
        table["{0} 已重新启动，继续消费输入队列"] = "{0} เริ่มใหม่แล้ว กำลังดึงงานจากคิวต่อ";
        table["{0} 正在停止（仅该工位）…"] = "{0} กำลังหยุด (เฉพาะสถานีนี้)…";
        table["{0} 故障注入已{1}，其他工位继续运行"] = "การจำลองฟอลต์ {0} {1}แล้ว สถานีอื่นทำงานต่อ";
        table["{0} 故障注入已{1}"] = "การจำลองฟอลต์ {0} {1}แล้ว";
        table["{0}不能为空"] = "{0} ต้องไม่ว่าง";
        table["{0}超出允许范围（最大 {1}）"] = "{0} เกินช่วงที่อนุญาต (สูงสุด {1})";
        table["{0}格式不正确（范围 {1}～{2}）"] = "รูปแบบ {0} ไม่ถูกต้อง (ช่วง {1}～{2})";
        table["{0}格式不正确（可填十进制或 0x 开头十六进制）"] =
            "รูปแบบ {0} ไม่ถูกต้อง (ใส่ทศนิยมหรือเลขฐาน 16 ที่ขึ้นต้นด้วย 0x)";
        table["CSV 文件|*.csv"] = "ไฟล์ CSV|*.csv";
        table["图片文件|*.png;*.jpg;*.jpeg;*.bmp"] = "ไฟล์รูปภาพ|*.png;*.jpg;*.jpeg;*.bmp";
        table["ECU 烧录机种"] = "รุ่นเขียนโปรแกรม ECU";
        table["ECU 烧录机种为内置机种，不可删除"] = "รุ่นเขียนโปรแกรม ECU เป็นรุ่นในตัว ลบไม่ได้";
        table["HAL 连续测试 {0} 轮"] = "ทดสอบต่อเนื่อง HAL {0} รอบ";
        table["HAL 连续测试次数"] = "จำนวนรอบทดสอบต่อเนื่อง HAL";
        table["HAL 连续测试次数至少为 1"] = "จำนวนรอบทดสอบต่อเนื่อง HAL ต้องอย่างน้อย 1";
        table["PLC 断线 · 重连退避中"] = "PLC ขาดการเชื่อมต่อ · กำลังรอเชื่อมต่อใหม่";
        table["PLC 在线 · 心跳 {0}"] = "PLC ออนไลน์ · ฮาร์ตบีต {0}";
        table["SN 输入错误"] = "SN ที่กรอกไม่ถูกต้อง";
        table["SN 已清空，壳体码已同时清除；请先扫描 SN"] = "ล้าง SN แล้วและล้างรหัสเปลือกด้วย; โปรดสแกน SN ก่อน";
        table["报警：壳体码不匹配任何配方规则，请检查标签后重新扫描"] =
            "แจ้งเตือน: รหัสเปลือกไม่ตรงกับกฎสูตรใดเลย โปรดตรวจป้ายแล้วสแกนใหม่";
        table["报警：壳体码不匹配任何配方规则，已清空，请重新扫描"] =
            "แจ้งเตือน: รหัสเปลือกไม่ตรงกับกฎสูตรใดเลย ล้างแล้ว โปรดสแกนใหม่";
        table["报警：请先扫描 SN，再扫描壳体码（壳体码已清空）"] =
            "แจ้งเตือน: โปรดสแกน SN ก่อน แล้วจึงสแกนรหัสเปลือก (ล้างรหัสเปลือกแล้ว)";
        table["报警已清空"] = "ล้างการแจ้งเตือนแล้ว";
        table["报警中心   {0}"] = "ศูนย์แจ้งเตือน   {0}";
        table["测试未开始：未通过人工确认（来源：{0}）"] = "ยังไม่เริ่มทดสอบ: ไม่ผ่านการยืนยันด้วยมือ (ที่มา: {0})";
        table["测试线已启动，未自动投料、未自动触发；点击「开始」并完成人工确认后进入测试"] =
            "เปิดไลน์ทดสอบแล้ว ยังไม่ป้อนงานและไม่ทริกเกอร์อัตโนมัติ; กด \"เริ่ม\" และยืนยันด้วยมือเพื่อเข้าสู่การทดสอบ";
        table["测试已开始（已通过人工确认，来源：{0}）"] = "เริ่มทดสอบแล้ว (ยืนยันด้วยมือแล้ว, ที่มา: {0})";
        table["测试运行中不能切换配方，请先停止当前测试。"] = "สลับสูตรไม่ได้ขณะทดสอบ โปรดหยุดการทดสอบก่อน";
        table["产线已停止"] = "ไลน์หยุดแล้ว";
        table["触发日志：{0}"] = "บันทึกทริกเกอร์: {0}";
        table["从机模拟"] = "จำลองสเลฟ";
        table["从机模拟启动失败：{0}"] = "เริ่มจำลองสเลฟไม่สำเร็จ: {0}";
        table["待开始"] = "รอเริ่ม";
        table["测试中"] = "กำลังทดสอบ";
        table["已暂停"] = "หยุดชั่วคราว";
        table["已停止"] = "หยุดแล้ว";
        table["已跳过"] = "ข้ามแล้ว";
        table["执行中"] = "กำลังทำงาน";
        table["分组"] = "กลุ่ม";
        table["待采集"] = "รอเก็บค่า";
        table["正常"] = "ปกติ";
        table["超限"] = "เกินขีดจำกัด";
        table["开启"] = "เปิด";
        table["关闭"] = "ปิด";
        table["开始测试"] = "เริ่มทดสอบ";
        table["继续测试"] = "ทดสอบต่อ";
        table["测试暂停"] = "หยุดทดสอบชั่วคราว";
        table["测试停止"] = "หยุดทดสอบ";
        table["单步"] = "ทีละขั้น";
        table["当前未屏蔽：权限校验按账号角色执行。"] = "ยังไม่ปิดตรวจสิทธิ์: ตรวจสิทธิ์ตามบทบาทบัญชี";
        table["当前账号「{0}」无此操作权限（需要 {1}）。"] =
            "บัญชี \"{0}\" ไม่มีสิทธิ์ดำเนินการนี้ (ต้องมี {1})";
        table["导出完成：{0}"] = "ส่งออกเสร็จ: {0}";
        table["导入 Logo 失败：{0}"] = "นำเข้าโลโก้ไม่สำเร็จ: {0}";
        table["到期时间：{0:yyyy-MM-dd HH:mm}"] = "วันหมดอายุ: {0:yyyy-MM-dd HH:mm}";
        table["登录"] = "เข้าสู่ระบบ";
        table["调试屏蔽仅限管理员使用，当前账号「{0}」无权限。"] =
            "การปิดตรวจสิทธิ์สำหรับผู้ดูแลระบบเท่านั้น บัญชี \"{0}\" ไม่มีสิทธิ์";
        table["屏蔽中"] = "กำลังปิดตรวจสิทธิ์";
        table["多工位测试上位机"] = "โปรแกรมทดสอบหลายสถานี";
        table["多工位测试上位机已在运行，请勿重复打开。"] = "โปรแกรมทดสอบหลายสถานีกำลังทำงานอยู่ ไม่ต้องเปิดซ้ำ";
        table["工厂 Logo"] = "โลโก้โรงงาน";
        table["工位: {0}"] = "สถานี: {0}";
        table["级别: {0}"] = "ระดับ: {0}";
        table["判定: {0}"] = "ผลตัดสิน: {0}";
        table["判定：{0} · 通过 {1} · 不良 {2}"] = "ผลตัดสิน: {0} · ผ่าน {1} · NG {2}";
        table["固件：{0}"] = "เฟิร์มแวร์: {0}";
        table["故障演练：ST3 工艺故障 → 复位 → ST4 相机断线 → PLC 断线 → 收尾复位"] =
            "ซ้อมเหตุขัดข้อง: ST3 ขัดข้องกระบวนการ → รีเซ็ต → ST4 กล้องหลุด → PLC หลุด → รีเซ็ตปิดท้าย";
        table["耗时(秒)"] = "ใช้เวลา (วินาที)";
        table["合计：Pass {0} · Fail {1} · 总数 {2} · 总良率 {3}%"] =
            "รวม: Pass {0} · Fail {1} · ทั้งหมด {2} · อัตราผ่านรวม {3}%";
        table["机种"] = "รุ่น";
        table["机种名称不能为空"] = "ชื่อรุ่นต้องไม่ว่าง";
        table["即将开始测试（来源：{0}）。\n\n请确认：现场已清场、工件与治具就位、安全门已关闭。\n\n是否开始？"] =
            "กำลังจะเริ่มทดสอบ (ที่มา: {0})\n\nโปรดยืนยัน: พื้นที่ปลอดคน ชิ้นงานและจิ๊กพร้อม ประตูนิรภัยปิดแล้ว\n\nเริ่มหรือไม่?";
        table["即将开始 {0} 烧录（来源：{1}）。\n\n请确认：ECU 已进入 Bootloader、烧录文件与机种参数正确、现场安全条件满足。\n\n是否开始？"] =
            "กำลังจะเริ่มเขียนโปรแกรม {0} (ที่มา: {1})\n\nโปรดยืนยัน: ECU อยู่ใน Bootloader ไฟล์และพารามิเตอร์ถูกต้อง สภาพหน้างานปลอดภัย\n\nเริ่มหรือไม่?";
        table["检测到系统时间异常。请校准系统时间后重启软件；若仍锁定，请联系供应商。"] =
            "ตรวจพบเวลาระบบผิดปกติ โปรดปรับเวลาแล้วรีสตาร์ท; หากยังล็อกอยู่โปรดติดต่อผู้จัดจำหน่าย";
        table["结束时间"] = "เวลาสิ้นสุด";
        table["开始时间"] = "เวลาเริ่ม";
        table["界面复位"] = "รีเซ็ตหน้าจอ";
        table["开始自动投料"] = "เริ่มป้อนงานอัตโนมัติ";
        table["手动投料"] = "ป้อนงานด้วยมือ";
        table["壳体码不匹配任何配方规则：\n{0}\n\n请检查产品标签后重新扫描。"] =
            "รหัสเปลือกไม่ตรงกับกฎสูตรใดเลย:\n{0}\n\nโปรดตรวจป้ายสินค้าแล้วสแกนใหม่";
        table["壳体码起始位"] = "ตำแหน่งเริ่มรหัสเปลือก";
        table["壳体码标识长度"] = "ความยาวรหัสเปลือก";
        table["壳体码起始位至少为 1"] = "ตำแหน่งเริ่มรหัสเปลือกต้องอย่างน้อย 1";
        table["壳体码标识长度至少为 1"] = "ความยาวรหัสเปลือกต้องอย่างน้อย 1";
        table["壳体码规则的标识内容与对应机种都不能为空"] =
            "เนื้อหารหัสและรุ่นของกฎรหัสเปลือกต้องไม่ว่าง";
        table["壳体码标识内容长度必须为 {0}：{1}"] =
            "ความยาวเนื้อหารหัสเปลือกต้องเป็น {0}: {1}";
        table["壳体码规则保存失败：{0}"] = "บันทึกกฎรหัสเปลือกไม่สำเร็จ: {0}";
        table["壳体码校验失败"] = "ตรวจรหัสเปลือกไม่ผ่าน";
        table["壳体码防错校验失败"] = "การตรวจสอบรหัสเปลือกแบบกันพลาดไม่ผ่าน";
        table["启动前壳体码防错（机种不一致时禁止启动）"] =
            "กันพลาดรหัสเปลือกก่อนเริ่ม (ห้ามเริ่มเมื่อเครื่องไม่ตรงกัน)";
        table["勾选后，点击开始测试时若壳体码与当前机种不一致会报警并禁止启动；取消勾选则不校验。"] =
            "เมื่อเปิด หากรหัสเปลือกไม่ตรงกับเครื่องปัจจุบัน ระบบจะแจ้งเตือนและห้ามเริ่มทดสอบ; เมื่อปิดจะไม่ตรวจสอบ";
        table["报警：壳体码属于 {0}，当前机种 {1}，已禁止启动"] =
            "แจ้งเตือน: รหัสเปลือกเป็นของ {0} แต่เครื่องปัจจุบันคือ {1} ห้ามเริ่มทดสอบ";
        table["壳体码与当前机种不一致，已禁止启动。\n壳体码：{0}\n对应机种：{1}\n当前机种：{2}\n\n请更换产品，或将机种切换到 {1} 后重新扫描。"] =
            "รหัสเปลือกไม่ตรงกับเครื่องปัจจุบัน ห้ามเริ่มทดสอบ\nรหัสเปลือก: {0}\nเครื่องที่ตรงกัน: {1}\nเครื่องปัจจุบัน: {2}\n\nโปรดเปลี่ยนชิ้นงาน หรือสลับเครื่องเป็น {1} แล้วสแกนใหม่";
        table["[{0:HH:mm:ss}] 防错：壳体码 {1} 对应机种 {2}，当前机种 {3}，已禁止启动"] =
            "[{0:HH:mm:ss}] กันพลาด: รหัสเปลือก {1} ตรงกับเครื่อง {2} แต่เครื่องปัจจุบันคือ {3} ห้ามเริ่มทดสอบ";
        table["连续失败次数过多，请重启软件后重试。"] = "ล้มเหลวติดกันหลายครั้ง โปรดรีสตาร์ทโปรแกรมแล้วลองใหม่";
        table["两次输入的密码不一致。"] = "รหัสผ่านที่กรอกสองครั้งไม่ตรงกัน";
        table["免登录、"] = "ไม่ต้องเข้าสู่ระบบ, ";
        table["配方：{0}"] = "สูตร: {0}";
        table["配方切换"] = "สลับสูตร";
        table["启动本工位"] = "เริ่มสถานีนี้";
        table["启用 {0}/3"] = "ใช้ {0}/3";
        table["请输入大于 0 的整数时长。"] = "โปรดใส่จำนวนเต็มมากกว่า 0";
        table["取消故障"] = "ยกเลิกฟอลต์";
        table["注入故障"] = "จำลองฟอลต์";
        table["权限不足"] = "สิทธิ์ไม่เพียงพอ";
        table["全部启用"] = "เปิดใช้ทั้งหมด";
        table["未启用"] = "ไม่ได้เปิดใช้";
        table["确定要重置 NP12 / NP13 的累计测试数据吗？"] =
            "ต้องการรีเซ็ตข้อมูลทดสอบสะสมของ NP12 / NP13 หรือไม่?";
        table["人工确认 · {0}"] = "ยืนยันด้วยมือ · {0}";
        table["扫码顺序错误"] = "ลำดับการสแกนผิด";
        table["尚未扫描 SN，不能输入壳体码。\n请先扫描 SN，再扫描壳体码。"] =
            "ยังไม่ได้สแกน SN จึงกรอกรหัสเปลือกไม่ได้\nโปรดสแกน SN ก่อน แล้วจึงสแกนรหัสเปลือก";
        table["烧录报告"] = "รายงานการเขียนโปรแกรม";
        table["烧录地址 0x{0:X8}"] = "ที่อยู่เขียนโปรแกรม 0x{0:X8}";
        table["烧录配置错误"] = "การตั้งค่าการเขียนโปรแกรมผิดพลาด";
        table["烧录配置加载失败：{0}"] = "โหลดการตั้งค่าการเขียนโปรแกรมไม่สำเร็จ: {0}";
        table["烧录未开始：未通过人工确认（来源：{0}）"] = "ยังไม่เริ่มเขียนโปรแกรม: ไม่ผ่านการยืนยันด้วยมือ (ที่มา: {0})";
        table["烧录已开始（已通过人工确认，来源：{0}）"] = "เริ่มเขียนโปรแกรมแล้ว (ยืนยันด้วยมือแล้ว, ที่มา: {0})";
        table["手动开始"] = "เริ่มด้วยมือ";
        table["停机异常：{0}"] = "หยุดระบบผิดพลาด: {0}";
        table["通过"] = "ผ่าน";
        table["吞吐 {0:F2} 件/s"] = "อัตราการผลิต {0:F2} ชิ้น/s";
        table["未指定"] = "ไม่ได้ระบุ";
        table["无法打开日志目录：{0}"] = "เปิดโฟลเดอร์บันทึกไม่ได้: {0}";
        table["相机 {0}/{1} 在线"] = "กล้องออนไลน์ {0}/{1}";
        table["新机种{0}"] = "รุ่นใหม่ {0}";
        table["序列：{0}"] = "ลำดับ: {0}";
        table["选择工厂 Logo"] = "เลือกโลโก้โรงงาน";
        table["选择烧录报告目录"] = "เลือกโฟลเดอร์รายงานการเขียนโปรแกรม";
        table["已保存"] = "บันทึกแล้ว";
        table["已持续 {0:F1}s"] = "ต่อเนื่อง {0:F1}s";
        table["已导出 {0} 条结果到 {1}"] = "ส่งออก {0} รายการไปยัง {1}";
        table["已导入工厂 Logo：{0}"] = "นำเข้าโลโก้โรงงานแล้ว: {0}";
        table["已开始自动投料，测试线连续运行"] = "เริ่มป้อนงานอัตโนมัติแล้ว ไลน์ทดสอบทำงานต่อเนื่อง";
        table["已模拟 {0} 相机断线 5 秒，仅影响该工位"] = "จำลองกล้อง {0} หลุด 5 วินาทีแล้ว กระทบเฉพาะสถานีนี้";
        table["已模拟 PLC 断线 4 秒，心跳与数据镜像进入重连退避"] =
            "จำลอง PLC หลุด 4 วินาทีแล้ว ฮาร์ตบีตและการมิเรอร์ข้อมูลเข้าสู่การรอเชื่อมต่อใหม่";
        table["已清除故障注入并复位 {0} 个异常工位"] = "ล้างการจำลองฟอลต์และรีเซ็ตสถานีที่ผิดปกติ {0} สถานีแล้ว";
        table["已手动投入一个工件（配方 {0}）"] = "ป้อนชิ้นงานด้วยมือหนึ่งชิ้นแล้ว (สูตร {0})";
        table["已暂停自动投料，在制工件继续运行"] = "หยุดป้อนงานอัตโนมัติชั่วคราว ชิ้นงานระหว่างผลิตทำงานต่อ";
        table["用户名或密码错误（已失败 {0} 次）。"] = "ชื่อผู้ใช้หรือรหัสผ่านผิด (ล้มเหลว {0} ครั้ง)";
        table["运行 {0:D2}:{1:D2}:{2:D2}"] = "ทำงาน {0:D2}:{1:D2}:{2:D2}";
        table["运行重试次数"] = "จำนวนลองใหม่ขณะทำงาน";
        table["暂停投料"] = "หยุดป้อนงานชั่วคราว";
        table["诊断间隔"] = "ช่วงห่างวินิจฉัย";
        table["正在启动 CH2/CH3 从机模拟…"] = "กำลังเริ่มจำลองสเลฟ CH2/CH3…";
        table["正在释放 CAN，请等待释放完成后再开始下一件"] =
            "กำลังปล่อย CAN โปรดรอให้เสร็จก่อนเริ่มชิ้นถัดไป";
        table["正在停机…"] = "กำลังหยุดระบบ…";
        table["正在优雅停机：停止投料 → 停调度器 → 逐个停止工位 → 停设备 → 停落盘…"] =
            "กำลังหยุดอย่างปลอดภัย: หยุดป้อนงาน → หยุดตัวจัดคิว → หยุดสถานีทีละตัว → หยุดอุปกรณ์ → หยุดการบันทึก…";
        table["至少保留一个通用测试机种"] = "ต้องเก็บรุ่นทดสอบทั่วไปไว้อย่างน้อยหนึ่งรุ่น";
        table["字段配置保存失败：{0}"] = "บันทึกการตั้งค่าฟิลด์ไม่สำเร็จ: {0}";
        table["字段配置读取失败：{0}"] = "อ่านการตั้งค่าฟิลด์ไม่สำเร็จ: {0}";
        table["最近结果 / 错误"] = "ผลล่าสุด / ข้อผิดพลาด";
        table["界面语言"] = "ภาษาหน้าจอ";
        table["耗时"] = "ใช้เวลา";
        table["开始"] = "เริ่ม";
        table["开始投料"] = "เริ่มป้อนชิ้นงาน";
        table["屏蔽时长不能超过 {0:F0} 天（月按 30 天折算），当前为 {1:F0} 天。"] =
            "ระยะเวลาปิดตรวจสิทธิ์ต้องไม่เกิน {0:F0} วัน (1 เดือน = 30 วัน) ปัจจุบัน {1:F0} วัน";
        table["{0}（原因：{1}，到期 {2:MM-dd HH:mm:ss}）"] = "{0} (เหตุผล: {1}, หมดอายุ {2:MM-dd HH:mm:ss})";
        table["CAN {0} {1}:{2}（{3}）· 波特率 {4} / 数据 {5}"] = "CAN {0} {1}:{2} ({3}) · บอดเรต {4} / ดาต้า {5}";
        table["主 ECU：请求 0x{0:X8} / 响应 0x{1:X8}（{2}）"] = "ECU หลัก: คำขอ 0x{0:X8} / ตอบกลับ 0x{1:X8} ({2})";
        table["CCU：请求 0x{0:X3} / 响应 0x{1:X3}（{2}）"] = "CCU: คำขอ 0x{0:X3} / ตอบกลับ 0x{1:X3} ({2})";
        table["请联系管理员续期：编辑 {0}\\license.json 中的 expiresAt 后重启软件。"] =
            "โปรดติดต่อผู้ดูแลระบบเพื่อต่ออายุ: แก้ expiresAt ใน {0}\\license.json แล้วรีสตาร์ทโปรแกรม";
        table["{0} · {1} · 授权剩余 {2} 天"] = "{0} · {1} · สิทธิ์เหลือ {2} วัน";
        table["{0}：{1}权限校验已放行；原因：{2}。调试结束后请及时关闭。"] =
            "{0}: {1}อนุญาตข้ามการตรวจสิทธิ์; เหตุผล: {2} โปรดปิดเมื่อเลิกดีบัก";
    }

    private static void AddEn()
    {
        var table = En;
        table[" · 机种 {0}"] = " · Model {0}";
        table[" · 免登录调试"] = " · Debug without sign-in";
        table[" · 配方 {0}"] = " · Recipe {0}";
        table[" · 请求 0x{0:X3} / 响应 0x{1:X3}"] = " · Request 0x{0:X3} / Response 0x{1:X3}";
        table["[{0:HH:mm:ss}] SN 未输入就扫描壳体码，已报警并清空壳体码"] =
            "[{0:HH:mm:ss}] Shell code scanned before SN; alarm raised and shell code cleared";
        table["[{0:HH:mm:ss}] 报告生成失败：{1}"] = "[{0:HH:mm:ss}] Failed to generate report: {1}";
        table["[{0:HH:mm:ss}] 报告已生成：{1}"] = "[{0:HH:mm:ss}] Report generated: {1}";
        table["[{0:HH:mm:ss}] 从机模拟释放失败：{1}"] = "[{0:HH:mm:ss}] Failed to release slave simulation: {1}";
        table["[{0:HH:mm:ss}] 壳体码 {1} 不匹配任何配方规则，已报警"] =
            "[{0:HH:mm:ss}] Shell code {1} does not match any recipe rule; alarm raised";
        table["[{0:HH:mm:ss}] 壳体码识别为 {1}，但测试运行中，未自动切换配方"] =
            "[{0:HH:mm:ss}] Shell code mapped to {1}, but a test is running; recipe not switched";
        table["[{0:HH:mm:ss}] 壳体码识别为 {1}，但未找到对应配方"] =
            "[{0:HH:mm:ss}] Shell code mapped to {1}, but no matching recipe was found";
        table["[{0:HH:mm:ss}] 壳体码识别为 {1}，已自动切换配方"] =
            "[{0:HH:mm:ss}] Shell code mapped to {1}; recipe switched automatically";
        table["[{0:HH:mm:ss}] 壳体码识别为 {1}，自动切换失败：{2}"] =
            "[{0:HH:mm:ss}] Shell code mapped to {1}; automatic recipe switch failed: {2}";
        table["[{0:HH:mm:ss}] HAL 连续测试开始：共 {1} 轮，沿用当前 SN/壳体码"] =
            "[{0:HH:mm:ss}] HAL continuous test started: {1} rounds with the current SN/shell code";
        table["[{0:HH:mm:ss}] HAL 连续测试已手动停止（已完成 {1}/{2} 轮）"] =
            "[{0:HH:mm:ss}] HAL continuous test stopped manually ({1}/{2} rounds done)";
        table["[{0:HH:mm:ss}] HAL 连续测试结束：共完成 {1}/{2} 轮"] =
            "[{0:HH:mm:ss}] HAL continuous test finished: {1}/{2} rounds done";
        table["[{0:HH:mm:ss}] HAL 连续测试：开始第 {1}/{2} 轮"] =
            "[{0:HH:mm:ss}] HAL continuous test: starting round {1}/{2}";
        table["[{0:HH:mm:ss}] 从机模拟已启动：CH2=主 ECU（0x{1:X}），CH3=CCU（0x{2:X}）"] =
            "[{0:HH:mm:ss}] Slave simulation started: CH2 = main ECU (0x{1:X}), CH3 = CCU (0x{2:X})";
        table["{0} · 正在释放 CAN"] = "{0} · Releasing CAN";
        table["{0} 烧录"] = "{0} Flashing";
        table["{0} 条"] = "{0} items";
        table["{0} 已停止，其他工位与调度器不受影响"] = "{0} stopped; other stations and the scheduler are unaffected";
        table["{0} 已重新启动，继续消费输入队列"] = "{0} restarted and is consuming the input queue";
        table["{0} 正在停止（仅该工位）…"] = "{0} is stopping (this station only)…";
        table["{0} 故障注入已{1}，其他工位继续运行"] = "Fault injection for {0} {1}; other stations keep running";
        table["{0} 故障注入已{1}"] = "Fault injection for {0} {1}";
        table["{0}不能为空"] = "{0} cannot be empty";
        table["{0}超出允许范围（最大 {1}）"] = "{0} exceeds the allowed range (max {1})";
        table["{0}格式不正确（范围 {1}～{2}）"] = "Invalid {0} format (range {1}–{2})";
        table["{0}格式不正确（可填十进制或 0x 开头十六进制）"] =
            "Invalid {0} format (decimal or 0x-prefixed hex)";
        table["CSV 文件|*.csv"] = "CSV files|*.csv";
        table["图片文件|*.png;*.jpg;*.jpeg;*.bmp"] = "Image files|*.png;*.jpg;*.jpeg;*.bmp";
        table["ECU 烧录机种"] = "ECU flash model";
        table["ECU 烧录机种为内置机种，不可删除"] = "The ECU flash model is built in and cannot be deleted";
        table["HAL 连续测试 {0} 轮"] = "HAL continuous test, {0} rounds";
        table["HAL 连续测试次数"] = "HAL continuous test count";
        table["HAL 连续测试次数至少为 1"] = "HAL continuous test count must be at least 1";
        table["PLC 断线 · 重连退避中"] = "PLC disconnected · backing off before reconnect";
        table["PLC 在线 · 心跳 {0}"] = "PLC online · heartbeat {0}";
        table["SN 输入错误"] = "SN input error";
        table["SN 已清空，壳体码已同时清除；请先扫描 SN"] = "SN cleared and the shell code cleared; scan the SN first";
        table["报警：壳体码不匹配任何配方规则，请检查标签后重新扫描"] =
            "Alarm: shell code does not match any recipe rule; check the label and rescan";
        table["报警：壳体码不匹配任何配方规则，已清空，请重新扫描"] =
            "Alarm: shell code does not match any recipe rule; cleared, please rescan";
        table["报警：请先扫描 SN，再扫描壳体码（壳体码已清空）"] =
            "Alarm: scan the SN before the shell code (shell code cleared)";
        table["报警已清空"] = "Alarms cleared";
        table["报警中心   {0}"] = "Alarm Center   {0}";
        table["测试未开始：未通过人工确认（来源：{0}）"] = "Test not started: manual confirmation denied (source: {0})";
        table["测试线已启动，未自动投料、未自动触发；点击「开始」并完成人工确认后进入测试"] =
            "Test line started; no auto feeding or auto trigger. Click Start and confirm manually to begin testing.";
        table["测试已开始（已通过人工确认，来源：{0}）"] = "Test started (manually confirmed, source: {0})";
        table["测试运行中不能切换配方，请先停止当前测试。"] = "Cannot switch recipe while running; stop the current test first.";
        table["产线已停止"] = "Line stopped";
        table["触发日志：{0}"] = "Trigger log: {0}";
        table["从机模拟"] = "Slave simulation";
        table["从机模拟启动失败：{0}"] = "Failed to start slave simulation: {0}";
        table["待开始"] = "Ready";
        table["测试中"] = "Testing";
        table["已暂停"] = "Paused";
        table["已停止"] = "Stopped";
        table["已跳过"] = "Skipped";
        table["执行中"] = "Running";
        table["分组"] = "Group";
        table["待采集"] = "Waiting";
        table["正常"] = "Normal";
        table["超限"] = "Out of range";
        table["开启"] = "on";
        table["关闭"] = "off";
        table["开始测试"] = "Start test";
        table["继续测试"] = "Resume test";
        table["测试暂停"] = "Test paused";
        table["测试停止"] = "Test stopped";
        table["单步"] = "Single step";
        table["当前未屏蔽：权限校验按账号角色执行。"] = "Bypass off: permission checks follow the account role.";
        table["当前账号「{0}」无此操作权限（需要 {1}）。"] = "Account \"{0}\" lacks this permission (requires {1}).";
        table["导出完成：{0}"] = "Export completed: {0}";
        table["导入 Logo 失败：{0}"] = "Failed to import logo: {0}";
        table["到期时间：{0:yyyy-MM-dd HH:mm}"] = "Expires: {0:yyyy-MM-dd HH:mm}";
        table["登录"] = "Sign in";
        table["调试屏蔽仅限管理员使用，当前账号「{0}」无权限。"] = "Debug bypass is admin-only; account \"{0}\" is not allowed.";
        table["屏蔽中"] = "Bypassed";
        table["多工位测试上位机"] = "MultiStation Tester";
        table["多工位测试上位机已在运行，请勿重复打开。"] = "MultiStation Tester is already running; do not open it again.";
        table["工厂 Logo"] = "Factory logo";
        table["工位: {0}"] = "Station: {0}";
        table["级别: {0}"] = "Level: {0}";
        table["判定: {0}"] = "Verdict: {0}";
        table["判定：{0} · 通过 {1} · 不良 {2}"] = "Verdict: {0} · Pass {1} · Fail {2}";
        table["固件：{0}"] = "Firmware: {0}";
        table["故障演练：ST3 工艺故障 → 复位 → ST4 相机断线 → PLC 断线 → 收尾复位"] =
            "Fault drill: ST3 process fault → reset → ST4 camera loss → PLC loss → final reset";
        table["耗时(秒)"] = "Elapsed (s)";
        table["合计：Pass {0} · Fail {1} · 总数 {2} · 总良率 {3}%"] = "Total: Pass {0} · Fail {1} · Total {2} · Overall yield {3}%";
        table["机种"] = "Model";
        table["机种名称不能为空"] = "Model name cannot be empty";
        table["即将开始测试（来源：{0}）。\n\n请确认：现场已清场、工件与治具就位、安全门已关闭。\n\n是否开始？"] =
            "About to start testing (source: {0}).\n\nPlease confirm: area cleared, workpiece and fixture in place, safety door closed.\n\nStart?";
        table["即将开始 {0} 烧录（来源：{1}）。\n\n请确认：ECU 已进入 Bootloader、烧录文件与机种参数正确、现场安全条件满足。\n\n是否开始？"] =
            "About to start flashing {0} (source: {1}).\n\nPlease confirm: ECU is in Bootloader, flash file and model parameters are correct, site is safe.\n\nStart?";
        table["检测到系统时间异常。请校准系统时间后重启软件；若仍锁定，请联系供应商。"] =
            "System time anomaly detected. Correct the system time and restart; if still locked, contact the supplier.";
        table["结束时间"] = "End time";
        table["开始时间"] = "Start time";
        table["界面复位"] = "UI reset";
        table["开始自动投料"] = "Start auto feed";
        table["手动投料"] = "Manual feed";
        table["壳体码不匹配任何配方规则：\n{0}\n\n请检查产品标签后重新扫描。"] =
            "Shell code does not match any recipe rule:\n{0}\n\nCheck the product label and rescan.";
        table["壳体码起始位"] = "Shell code start position";
        table["壳体码标识长度"] = "Shell code segment length";
        table["壳体码起始位至少为 1"] = "Shell code start position must be at least 1";
        table["壳体码标识长度至少为 1"] = "Shell code segment length must be at least 1";
        table["壳体码规则的标识内容与对应机种都不能为空"] =
            "Both the segment and the recipe are required in a shell code rule";
        table["壳体码标识内容长度必须为 {0}：{1}"] =
            "Shell code segment length must be {0}: {1}";
        table["壳体码规则保存失败：{0}"] = "Failed to save shell code rules: {0}";
        table["壳体码校验失败"] = "Shell code validation failed";
        table["壳体码防错校验失败"] = "Shell code mismatch";
        table["启动前壳体码防错（机种不一致时禁止启动）"] =
            "Shell code poka-yoke before start (block start on model mismatch)";
        table["勾选后，点击开始测试时若壳体码与当前机种不一致会报警并禁止启动；取消勾选则不校验。"] =
            "When enabled, starting is blocked with an alarm if the shell code does not match the current model; when disabled, no check is performed.";
        table["报警：壳体码属于 {0}，当前机种 {1}，已禁止启动"] =
            "Alarm: shell code belongs to {0}, current model is {1}; start blocked";
        table["壳体码与当前机种不一致，已禁止启动。\n壳体码：{0}\n对应机种：{1}\n当前机种：{2}\n\n请更换产品，或将机种切换到 {1} 后重新扫描。"] =
            "Shell code does not match the current model; start blocked.\nShell code: {0}\nDetected model: {1}\nCurrent model: {2}\n\nReplace the product, or switch the model to {1} and scan again.";
        table["[{0:HH:mm:ss}] 防错：壳体码 {1} 对应机种 {2}，当前机种 {3}，已禁止启动"] =
            "[{0:HH:mm:ss}] Poka-yoke: shell code {1} maps to model {2}, current model {3}; start blocked";
        table["连续失败次数过多，请重启软件后重试。"] = "Too many failures; restart the software and try again.";
        table["两次输入的密码不一致。"] = "The two passwords do not match.";
        table["免登录、"] = "no sign-in, ";
        table["配方：{0}"] = "Recipe: {0}";
        table["配方切换"] = "Recipe switch";
        table["启动本工位"] = "Start this station";
        table["启用 {0}/3"] = "Using {0}/3";
        table["请输入大于 0 的整数时长。"] = "Enter an integer greater than 0.";
        table["取消故障"] = "Clear fault";
        table["注入故障"] = "Inject fault";
        table["权限不足"] = "Insufficient permission";
        table["全部启用"] = "All enabled";
        table["未启用"] = "Disabled";
        table["确定要重置 NP12 / NP13 的累计测试数据吗？"] = "Reset accumulated test data for NP12 / NP13?";
        table["人工确认 · {0}"] = "Manual confirmation · {0}";
        table["扫码顺序错误"] = "Wrong scan order";
        table["尚未扫描 SN，不能输入壳体码。\n请先扫描 SN，再扫描壳体码。"] =
            "SN not scanned yet; cannot enter the shell code.\nScan the SN first, then the shell code.";
        table["烧录报告"] = "Flash report";
        table["烧录地址 0x{0:X8}"] = "Flash address 0x{0:X8}";
        table["烧录配置错误"] = "Flash configuration error";
        table["烧录配置加载失败：{0}"] = "Failed to load flash configuration: {0}";
        table["烧录未开始：未通过人工确认（来源：{0}）"] = "Flashing not started: manual confirmation denied (source: {0})";
        table["烧录已开始（已通过人工确认，来源：{0}）"] = "Flashing started (manually confirmed, source: {0})";
        table["手动开始"] = "Manual start";
        table["停机异常：{0}"] = "Shutdown error: {0}";
        table["通过"] = "Pass";
        table["吞吐 {0:F2} 件/s"] = "Throughput {0:F2} pcs/s";
        table["未指定"] = "Not specified";
        table["无法打开日志目录：{0}"] = "Cannot open the log folder: {0}";
        table["相机 {0}/{1} 在线"] = "Cameras online {0}/{1}";
        table["新机种{0}"] = "New model {0}";
        table["序列：{0}"] = "Sequence: {0}";
        table["选择工厂 Logo"] = "Select factory logo";
        table["选择烧录报告目录"] = "Select flash report folder";
        table["已保存"] = "Saved";
        table["已持续 {0:F1}s"] = "For {0:F1}s";
        table["已导出 {0} 条结果到 {1}"] = "Exported {0} results to {1}";
        table["已导入工厂 Logo：{0}"] = "Factory logo imported: {0}";
        table["已开始自动投料，测试线连续运行"] = "Auto feeding started; the test line runs continuously";
        table["已模拟 {0} 相机断线 5 秒，仅影响该工位"] = "Simulated a 5 s camera loss on {0}; only that station is affected";
        table["已模拟 PLC 断线 4 秒，心跳与数据镜像进入重连退避"] =
            "Simulated a 4 s PLC loss; heartbeat and data mirroring back off for reconnect";
        table["已清除故障注入并复位 {0} 个异常工位"] = "Cleared fault injection and reset {0} faulted stations";
        table["已手动投入一个工件（配方 {0}）"] = "Manually fed one workpiece (recipe {0})";
        table["已暂停自动投料，在制工件继续运行"] = "Auto feeding paused; WIP workpieces keep running";
        table["用户名或密码错误（已失败 {0} 次）。"] = "Wrong username or password (failures: {0}).";
        table["运行 {0:D2}:{1:D2}:{2:D2}"] = "Uptime {0:D2}:{1:D2}:{2:D2}";
        table["运行重试次数"] = "Runtime retry count";
        table["暂停投料"] = "Pause feeding";
        table["诊断间隔"] = "Diagnostic interval";
        table["正在启动 CH2/CH3 从机模拟…"] = "Starting CH2/CH3 slave simulation…";
        table["正在释放 CAN，请等待释放完成后再开始下一件"] =
            "Releasing CAN; wait until it completes before starting the next unit";
        table["正在停机…"] = "Shutting down…";
        table["正在优雅停机：停止投料 → 停调度器 → 逐个停止工位 → 停设备 → 停落盘…"] =
            "Graceful shutdown: stop feeding → stop scheduler → stop stations → stop devices → flush logs…";
        table["至少保留一个通用测试机种"] = "Keep at least one general test model";
        table["字段配置保存失败：{0}"] = "Failed to save field settings: {0}";
        table["字段配置读取失败：{0}"] = "Failed to read field settings: {0}";
        table["最近结果 / 错误"] = "Last result / error";
        table["界面语言"] = "Interface language";
        table["耗时"] = "Elapsed";
        table["开始"] = "Start";
        table["开始投料"] = "Start feeding";
        table["屏蔽时长不能超过 {0:F0} 天（月按 30 天折算），当前为 {1:F0} 天。"] =
            "Bypass duration cannot exceed {0:F0} days (1 month = 30 days); current {1:F0} days.";
        table["{0}（原因：{1}，到期 {2:MM-dd HH:mm:ss}）"] = "{0} (reason: {1}, expires {2:MM-dd HH:mm:ss})";
        table["CAN {0} {1}:{2}（{3}）· 波特率 {4} / 数据 {5}"] = "CAN {0} {1}:{2} ({3}) · baud {4} / data {5}";
        table["主 ECU：请求 0x{0:X8} / 响应 0x{1:X8}（{2}）"] = "Main ECU: request 0x{0:X8} / response 0x{1:X8} ({2})";
        table["CCU：请求 0x{0:X3} / 响应 0x{1:X3}（{2}）"] = "CCU: request 0x{0:X3} / response 0x{1:X3} ({2})";
        table["请联系管理员续期：编辑 {0}\\license.json 中的 expiresAt 后重启软件。"] =
            "Contact the administrator to renew: edit expiresAt in {0}\\license.json and restart the software.";
        table["{0} · {1} · 授权剩余 {2} 天"] = "{0} · {1} · {2} days of license left";
        table["{0}：{1}权限校验已放行；原因：{2}。调试结束后请及时关闭。"] =
            "{0}: {1}permission checks bypassed; reason: {2}. Turn it off after debugging.";
    }
}
