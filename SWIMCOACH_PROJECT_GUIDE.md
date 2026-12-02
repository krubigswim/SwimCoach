# SwimCoach Project Guide
คู่มือส่งต่อโปรเจกต์สำหรับเจ้าของแอปและผู้ช่วย AI คนใหม่

> อ่านไฟล์นี้ก่อนแก้ไขโค้ดทุกครั้ง และตรวจสอบสถานะจริงจาก branch `main` อีกครั้ง เพราะโค้ดและเวอร์ชันอาจเปลี่ยนหลังจากคู่มือนี้ได้รับการอัปเดต

## 1. ข้อมูลโปรเจกต์

- Repository: https://github.com/krubigswim/SwimCoach
- Default branch: `main`
- App: SwimCoach — แอปจับเวลาและบันทึกผลการฝึกซ้อมว่ายน้ำ
- Framework: .NET MAUI 10 / C#
- Android target: `net10.0-android`
- Android architecture สำหรับ APK ที่แจก: `android-arm64`
- Application ID / Package name: `com.swimkrubig.swimcoach`
- เวอร์ชันที่ยืนยันล่าสุดในคู่มือนี้: **v1.8**
- Android Version Code: **6**
- การแจกจ่าย: APK ผ่าน GitHub Releases และตรวจสอบอัปเดตผ่าน `latest.json`

## 2. โครงสร้างไฟล์หลัก

| ไฟล์ | หน้าที่ |
|---|---|
| `MainPage.xaml` | หน้าแอปหลัก (โครงสร้าง XAML) |
| `MainPage.xaml.cs` | UI, Stopwatch, Athlete Management, History, CSV และการจัดเก็บข้อมูลหลัก |
| `App.xaml` / `App.xaml.cs` | การตั้งค่าและ lifecycle ของแอป |
| `AppShell.xaml.cs` | Shell / หน้าหลักของแอป |
| `AppUpdateService.cs` | ตรวจสอบ ดาวน์โหลด ตรวจ SHA-256 และเปิดตัวติดตั้ง APK |
| `SwimCoach.csproj` | Target framework, Package ID และเวอร์ชัน |
| `.github/workflows/android-release.yml` | GitHub Actions สำหรับ Build และเผยแพร่ APK |
| `latest.json` | ข้อมูลเวอร์ชันล่าสุดที่แอปใช้ตรวจสอบ Auto Update |
| `README-AUTO-UPDATE.md` | เอกสารระบบ Auto Update เดิม |

ปัจจุบัน logic หลักจำนวนมากอยู่ใน `MainPage.xaml.cs` ก่อนแยกหรือย้ายโค้ด ต้องตรวจสอบ event handlers, state และจุดเรียกใช้งานทั้งหมด เพื่อไม่ให้ฟังก์ชันเดิมเสียหาย

## 3. ข้อกำหนดสำคัญด้านข้อมูลนักกีฬาและความเป็นส่วนตัว

**ห้ามเปลี่ยนนโยบายนี้โดยไม่ได้รับอนุญาตจากเจ้าของแอป**

- ไม่ต้องมีระบบสมัครสมาชิกหรือเข้าสู่ระบบ
- ไม่อัปโหลดข้อมูลนักกีฬา ประวัติการฝึกซ้อม หรือข้อมูลส่วนบุคคลไป GitHub หรือ Cloud
- ข้อมูลของผู้ใช้แต่ละคนต้องอยู่ในอุปกรณ์ของผู้ใช้นั้นเท่านั้น
- ไฟล์ข้อมูลหลักในแอปปัจจุบันคือ `swim-training-data.json` ภายใต้ `FileSystem.AppDataDirectory`
- CSV Export/Import เป็นการทำงานกับไฟล์ที่ผู้ใช้เลือกหรือจัดเก็บในเครื่อง ไม่ใช่การส่งข้อมูลขึ้น Cloud
- GitHub ใช้เก็บ source code, workflow, manifest และไฟล์ APK สำหรับแจกจ่ายเท่านั้น
- ห้ามใส่ข้อมูลนักกีฬาจริงลงใน source code, commit, issue หรือ log ที่เผยแพร่สาธารณะ

### กฎ BirthDate / Age

- ให้จัดเก็บวันเดือนปีเกิดในฟิลด์ `BirthDate`
- **ห้ามเก็บ Age เป็นข้อมูลถาวร และห้าม Export Age เป็นฟิลด์ข้อมูลหลัก**
- คำนวณอายุจาก `BirthDate` ตามวันที่อ้างอิงหรือปี/ฤดูกาลแข่งขันที่ต้องการทุกครั้ง
- เหตุผล: อายุและรุ่นการแข่งขันเปลี่ยนไปในแต่ละปี
- เมื่อแก้ CSV Export/Import ต้องรักษา `BirthDate` ให้ครบถ้วน และตรวจสอบการนำเข้ากลับ โดยไม่ทำให้วันเกิดเดิมสูญหายหรือถูกเขียนทับโดยไม่ตั้งใจ

## 4. ระบบ Auto Update และการเผยแพร่ APK

แนวทางปัจจุบันคือแจก APK เองผ่าน GitHub Releases (ไม่ใช่ Google Play) โดยแอป Android ตรวจสอบไฟล์ `latest.json` ที่:

`https://raw.githubusercontent.com/krubigswim/SwimCoach/main/latest.json`

เมื่อพบ Version Code ใหม่ แอปจะแจ้งผู้ใช้ ผู้ใช้เลือก Update Now หรือ Later ได้ ระบบดาวน์โหลด APK ลง cache ตรวจสอบ SHA-256 ก่อนเปิด Android Package Installer ทั้งนี้ Android อาจให้ผู้ใช้ยืนยันการติดตั้งหรืออนุญาตติดตั้งจากแอปนี้ การตรวจสอบอัปเดตล้มเหลวต้องไม่ทำให้แอปเปิดใช้งานไม่ได้เมื่อออฟไลน์

### กฎเวอร์ชัน

- `ApplicationDisplayVersion` ใน `SwimCoach.csproj` คือเวอร์ชันที่ผู้ใช้เห็น เช่น `1.8`
- `ApplicationVersion` คือ Android Version Code เป็นจำนวนเต็ม และต้องเพิ่มขึ้นทุก release เช่น `6` → `7`
- ค่าใน workflow (release tag/name และ manifest ที่ workflow สร้าง) ต้องสอดคล้องกับค่าใน project
- `latest.json` ต้องมี Version Code, Version Name, APK URL และ SHA-256 ที่ตรงกับ APK ที่เผยแพร่จริง
- ห้ามเผยแพร่ manifest ที่ชี้ไปยัง APK คนละเวอร์ชัน หรือ SHA-256 ไม่ตรง
- ก่อน release ให้ตรวจ workflow ทั้งไฟล์ เพราะค่าบางส่วนใน workflow ปัจจุบันระบุเวอร์ชันแบบ hardcode
- ตรวจสอบ GitHub Actions ว่า Build, ตรวจลายเซ็น และ Publish สำเร็จ แล้วตรวจ Release asset และ `latest.json` อีกครั้ง

### การเซ็น APK — สำคัญมาก

แอปที่ติดตั้งอยู่จะอัปเดตทับได้ก็ต่อเมื่อ APK ใหม่ใช้ signing certificate เดิมที่ตรงกัน

- ต้องใช้ keystore เดิมทุกครั้ง ห้ามสร้าง keystore ใหม่แทน
- ห้ามเปลี่ยน alias หรือรหัสผ่านโดยพลการ
- ห้ามขอให้เจ้าของแอปส่งรหัสผ่านหรือไฟล์ keystore ผ่านแชต
- ห้าม commit keystore, รหัสผ่าน หรือค่า secret ลง repository
- GitHub Actions ใช้ Repository Secrets ชื่อ:
  - `ANDROID_KEYSTORE_BASE64`
  - `ANDROID_KEYSTORE_PASSWORD`
  - `ANDROID_KEY_ALIAS`
  - `ANDROID_KEY_PASSWORD`
- เก็บสำเนา keystore เดิมไว้อย่างปลอดภัย และไม่ลบ secrets ที่ใช้งานอยู่
- Workflow ปัจจุบันตรวจ SHA-256 fingerprint ของ certificate ก่อน Publish เพื่อป้องกันการปล่อย APK ที่เซ็นด้วยกุญแจผิด
- หากจำเป็นต้องเปลี่ยน certificate ต้องวางแผน migration แยกต่างหากก่อน ห้ามทดลองกับ release ที่ผู้ใช้ใช้งานจริง

## 5. คำสั่ง Build สำหรับ Windows PowerShell

คำสั่งตัวอย่างสำหรับ build APK ARM64 ในเครื่อง (ต้องติดตั้ง .NET 10 MAUI Android workload และ Android SDK ให้พร้อม):

```powershell
dotnet restore .\SwimCoach.csproj -p:BuildAndroidOnly=true

dotnet publish .\SwimCoach.csproj -f net10.0-android -c Release -r android-arm64 -p:BuildAndroidOnly=true -p:AndroidPackageFormats=apk
```

คำสั่งนี้เป็นตัวอย่าง build ในเครื่องเท่านั้น การเซ็น APK สำหรับ release ต้องใช้การตั้งค่า signing ที่ถูกต้องและ certificate เดิม โดย workflow บน GitHub Actions เป็นกระบวนการ release ที่กำหนดไว้ใน repository

## 6. แนวทางทำงานเมื่อใช้ ChatGPT บัญชีใหม่

1. เปิด ChatGPT ด้วยบัญชีใหม่ แล้วส่งลิงก์ repository นี้
2. ให้ผู้ช่วยอ่านไฟล์ `SWIMCOACH_PROJECT_GUIDE.md`, `README-AUTO-UPDATE.md`, `SwimCoach.csproj`, `MainPage.xaml.cs`, `AppUpdateService.cs` และ workflow ก่อนเสนอการแก้ไข
3. ให้ตรวจสอบ branch `main`, commit ล่าสุด, เวอร์ชันใน project, manifest และ Release ล่าสุดก่อนเริ่มงาน
4. อธิบายสิ่งที่จะเปลี่ยนและไฟล์ที่เกี่ยวข้องก่อนแก้โค้ด
5. หลังแก้ไข ให้ตรวจ diff และยืนยันผลบน GitHub
6. **ห้าม Build, สร้าง Release หรือเผยแพร่ APK จนกว่าเจ้าของแอปจะสั่งอย่างชัดเจน**
7. อย่าคาดเดาว่าการแก้ไขสำเร็จ ต้องตรวจสอบไฟล์หรือผล Actions จริงก่อนรายงาน

### Prompt สำหรับเริ่มงานกับ ChatGPT บัญชีใหม่

คัดลอกข้อความนี้ไปใช้ได้:

> ฉันเป็นเจ้าของแอป SwimCoach โปรดทำงานต่อจาก repository https://github.com/krubigswim/SwimCoach
>
> ก่อนเริ่ม ให้เปิดอ่าน SWIMCOACH_PROJECT_GUIDE.md และตรวจสอบโค้ดปัจจุบันบน branch main รวมถึง commit ล่าสุด ห้ามใช้ความจำหรือสมมติว่าโค้ดยังเหมือนเวอร์ชันก่อน
>
> โปรเจกต์นี้ใช้ .NET MAUI 10, Android target net10.0-android, package ID com.swimkrubig.swimcoach แจก APK ผ่าน GitHub Releases และมี Smart Auto Update ผ่าน latest.json
>
> ปฏิบัติตามนโยบายข้อมูลอย่างเคร่งครัด: ข้อมูลนักกีฬาและประวัติฝึกซ้อมอยู่ในเครื่องผู้ใช้ ไม่อัปโหลดขึ้น Cloud; เก็บ BirthDate เท่านั้น ไม่เก็บหรือ Export Age แบบถาวร และคำนวณอายุจาก BirthDate ตามปี/ฤดูกาลแข่งขัน
>
> ต้องรักษา signing keystore/certificate เดิม ห้ามสร้างใหม่ ห้ามขอหรือเปิดเผย passwords, keystore หรือ GitHub Secrets และห้ามเปลี่ยน package ID
>
> ตรวจสอบผลกระทบก่อนแก้ไข แก้เฉพาะส่วนที่จำเป็น รักษาฟังก์ชันเดิมและข้อมูลผู้ใช้ ตรวจ diff และยืนยันการเปลี่ยนแปลงบน GitHub
>
> ห้าม Build หรือ Publish Release จนกว่าฉันจะสั่งอย่างชัดเจน
>
> งานที่ฉันต้องการให้ทำต่อคือ: [พิมพ์งานที่ต้องการ]

## 7. Feature requests / ความต้องการ UI ที่เจ้าของแอปเคยระบุ

ใช้รายการนี้เป็นบริบทประกอบเท่านั้น ต้องตรวจสอบโค้ดปัจจุบันก่อนแก้ เพราะบางรายการอาจทำเสร็จแล้วหรือมีการเปลี่ยนแปลงเพิ่มเติม

- Athlete Management และ Swim Setup ย่อ/ขยายได้ โดยหน้าที่ย่อแสดงเฉพาะข้อมูลที่เลือก
- Athlete Management เมื่อเปิดแอป: ถ้ามีนักกีฬาบันทึกไว้ให้ย่อ หากยังไม่มีให้ขยาย
- History แสดงหมายเลขลำดับรายการ และแก้ไข/ลบรายการที่เลือกได้
- Clear All ต้องมีโจทย์คำนวณง่าย ๆ เพื่อยืนยันก่อนล้างข้อมูลทั้งหมด
- START WITH SOUND ใช้เสียงปล่อยตัว และมีการสุ่ม delay ตามค่าที่เจ้าของแอประบุในรอบล่าสุด
- START WITH SOUND ต้องมีสีแตกต่างจาก START NOW; PAUSE/STOP สีแดง; LAP ใช้โทนสีที่แยกจาก STREAMLINE
- ชื่อแอปด้านบนแสดงเวอร์ชันต่อท้ายชื่อ SwimCoach

## 8. สถานะ Release ที่บันทึกไว้

| รายการ | ค่าที่บันทึก |
|---|---|
| Latest confirmed release | v1.8 |
| Version Code | 6 |
| Package ID | com.swimkrubig.swimcoach |
| APK asset | `SwimCoach.apk` |
| Release URL | https://github.com/krubigswim/SwimCoach/releases/tag/v1.8 |
| APK URL | https://github.com/krubigswim/SwimCoach/releases/download/v1.8/SwimCoach.apk |

ข้อมูลสถานะนี้เป็น snapshot ณ วันที่จัดทำคู่มือ ต้องตรวจสอบ GitHub Releases และ `latest.json` ก่อนดำเนินการ release ครั้งถัดไป
