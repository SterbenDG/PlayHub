# Plan de Lansare pe Git & GitHub — PlayHub v1.2.0

Acest ghid acoperă tot ce ai nevoie pentru a publica **PlayHub** pe GitHub cu drepturi de autor (licență MIT), versiuni oficiale (`Releases`) și distribuție simplă pentru prieteni.

---

## 1. Ce este deja pregătit în acest proiect (`C:\Antigravity\PlayHub`)

- `LICENSE` — **Licență MIT** oficială (`Copyright (c) 2026 Sterben`).
- `src\PlayHub.cs` & `src\PlayHubInstaller.cs` — codul sursă include metadate oficiale Windows (`AssemblyTitle`, `AssemblyProduct`, `AssemblyCopyright`, `AssemblyVersion = 1.2.0.0`).
- `.gitignore` — previne urcarea pe Git a fișierelor compilate (`.exe`), cache-urilor și fișierelor tale personale (`favorites.txt`, `settings.txt`, `stats.txt`).
- `README.md` & `CHANGELOG.md` — documentație completă pentru pagina principală a repository-ului.
- `build.ps1` — compilează atât `release\PlayHub.exe`, cât și installer-ul standalone **`release\PlayHub_Setup.exe`**.

---

## 2. Drepturi de Autor & Protecție (MIT License)

Prin fișierul `LICENSE` și antetele `[assembly: AssemblyCopyright(...)]` din binar:
- Ești recunoscut legal ca autor al codului (`Copyright (c) 2026 Sterben`).
- Oricine folosește, modifică sau redistribuie codul **este obligat** să păstreze mențiunea ta de copyright și textul licenței MIT.
- Include clauza standard de exonerare de răspundere (`THE SOFTWARE IS PROVIDED "AS IS"`), importantă atunci când împarți software gratuit pe internet.
- **Recomandare:** Pune un link către repository-ul tău GitHub și în `README.md` după ce creezi repo-ul.

---

## 3. Instalare Git & Primul Push pe GitHub

*(Momentan `git` nu este instalat pe PC.)*

### Pasul 1 — Instalează Git (din PowerShell):
```powershell
winget install --id Git.Git -e --source winget
```
*(Apoi redeschide PowerShell și configurează-ți numele și emailul de autor:)*
```powershell
git config --global user.name "Sterben"
git config --global user.email "emailul-tau@example.com"
```

### Pasul 2 — Creează repository-ul pe GitHub:
1. Intră pe [github.com/new](https://github.com/new).
2. Repository name: **`PlayHub`**
3. Visibility: **Public** (recomandat pentru portofoliu și prieteni) sau **Private**.
4. **NU** bifa „Add a README” sau „Add a license” (există deja local).
5. Apasă **Create repository** și copiază linkul HTTPS (ex. `https://github.com/USERNAME/PlayHub.git`).

### Pasul 3 — Inițializează și urcă codul din `C:\Antigravity\PlayHub`:
```powershell
cd C:\Antigravity\PlayHub
git init
git branch -M main
git add .
git commit -m "feat: PlayHub v1.2.0 with themes, posters, auto-scan, and installer"
git remote add origin https://github.com/USERNAME/PlayHub.git
git push -u origin main
```

---

## 4. Cum creezi un Release oficial (`v1.2.0`) cu `PlayHub_Setup.exe`

Prietenii **nu** trebuie să descarce codul sursă și nici să îl compileze — folosești secțiunea **Releases** de pe GitHub:

1. Creează tag-ul versiunii:
   ```powershell
   git tag -a v1.2.0 -m "PlayHub v1.2.0"
   git push origin v1.2.0
   ```
2. Pe pagina repository-ului de pe GitHub, dă click pe **Releases → Draft a new release**.
3. Alege tag-ul **`v1.2.0`**, titlu **`PlayHub v1.2.0`**, și lipește notele din `CHANGELOG.md`.
4. Trage fișierul **`C:\Antigravity\PlayHub\release\PlayHub_Setup.exe`** în zona *Attach binaries by dropping them here*.
5. Apasă **Publish release**.

Acum le poți trimite prietenilor direct linkul de download (ex. `https://github.com/USERNAME/PlayHub/releases/latest`) sau le poți trimite direct `PlayHub_Setup.exe`!

---

## 5. Despre avertismentul Windows SmartScreen (important pentru prieteni)

Deoarece `PlayHub_Setup.exe` este un executabil nou și nu este semnat cu un certificat digital plătit (*Code Signing Certificate*, care costă câteva sute $/an), Windows SmartScreen poate afișa la prieteni mesajul *„Windows protected your PC”* la prima rulare.

- **Soluția rapidă pentru prieteni:** Click pe **More info → Run anyway** (pentru că știi că este compilat din codul tău).
- **Transparență pe GitHub:** Menționează asta scurt în `README.md` / Release Notes și încurajează-i să verifice codul sursă open-source (`src\PlayHub.cs`, `src\PlayHubInstaller.cs`) sau să compileze singuri cu `.\build.ps1`.
- **Bonus profesional:** Poți adăuga ulterior în repo un workflow **GitHub Actions** (`.github/workflows/release.yml`) care rulează `build.ps1` pe un runner Windows al GitHub la fiecare tag `v*` — astfel utilizatorii văd că `.exe`-ul din Releases a fost construit automat din codul public, fără intervenție manuală.

---

## 6. Checklist rapid înainte de publicare

- [x] Licență MIT (`LICENSE`) și drepturi de autor în binary (`AssemblyCopyright`)
- [x] `.gitignore` configurat (fără fișiere personale sau binare în Git)
- [x] Installer standalone testat (`PlayHub_Setup.exe` + Uninstall în Windows Apps)
- [x] Suport portabil pentru prieteni (`+ Add Game / Folder`, auto-scan Steam & Epic)
- [ ] Instalare Git & creare repo GitHub
- [ ] Adăugare 2-3 screenshot-uri ale aplicației în `README.md` (Midnight, Cyber Neon, Posters View — crește enorm atractivitatea paginii!)
- [ ] Publicare Release `v1.2.0` cu `PlayHub_Setup.exe` atașat
