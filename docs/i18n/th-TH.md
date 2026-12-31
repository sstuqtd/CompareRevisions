# CompareRevisions · ไทย

[English](../../README.en.md) · [简体中文](../../README.md)

## ดาวน์โหลด · [v1.0.3](https://github.com/sstuqtd/CompareRevisions/releases/tag/v1.0.3)

- [Windows x64](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-win-x64.zip)
- [macOS 14+ Apple Silicon](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-osx-arm64.zip)
- [macOS 14+ Intel](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-osx-x64.zip)
- [Linux x64](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-linux-x64.tar.gz)
- [เช็คซัม](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/SHA256SUMS.txt)

รุ่น macOS ไม่ได้ลงนามและยังไม่ได้ทดสอบบน Mac

## เริ่มต้นอย่างรวดเร็ว

แยกไฟล์เก็บถาวรและติดตั้งไคลเอนต์บรรทัดคำสั่ง Subversion เปิดสำเนาที่ใช้งานได้หรือ URL ของที่เก็บ โหลดบันทึก เลือกการแก้ไขสองรายการแล้วเปรียบเทียบ ไฟล์ที่ถูกลบจะถูกข้ามระหว่างการส่งออก

![ประวัติการแก้ไข · ไทย](../screenshots/compare-th-TH.png)

## ภาษา · JSON

**การตั้งค่า → เปิดโฟลเดอร์ภาษา** → `th-TH.json` → **โหลดคำแปลซ้ำ**

หากต้องการแก้ไขคำแปล ให้เปิดโฟลเดอร์ภาษาในการตั้งค่า แก้ไขไฟล์ JSON สำหรับภาษาของคุณ เก็บตัวยึดตำแหน่งที่เป็นตัวเลขไว้ไม่เปลี่ยนแปลง จากนั้นโหลดคำแปลซ้ำ

หากต้องการเพิ่มภาษา ให้คัดลอก [`da-DK.json`](../examples/da-DK.json) ไปยังโฟลเดอร์นี้ คลิก **โหลดคำแปลซ้ำ** ปิดการตั้งค่าแล้วเลือก **Dansk (da-DK)**

[`th-TH.json`](../../src/CompareRevisions.Core/Locales/th-TH.json)

![การตั้งค่า · ไทย](../screenshots/languages-th-TH.png)
