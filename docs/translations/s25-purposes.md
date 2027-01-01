# S25: Unübersetzte Zwecke und weitere Rohschlüssel in der Oberfläche

Datum: 2026-12-29. Betroffen: `src/MusicianTax.Desktop/Services/Display.cs`, `Localization/Texts.cs`,
alle 14 Kataloge in `Localization/Languages/`.

## Was unübersetzt war

- **Zwecke im Hinweis `ExcludedNoPosition`** („keine EÜR-Zeile für diesen Zweck: {0}“, Liste „Nicht
  in den Summen“ des Steuerentwurfs). `TaxDraftBuilder` schreibt `no position for <zweck>` mit dem internen
  Schlüssel (`booking_commission`, `tax_office` …). `Display.Purpose()` ersetzte nur `_` durch ein
  Leerzeichen, in jeder Sprache stand also z. B. „booking commission“. Es gab keine Texte für Zwecke.
  Betroffen sind alle 22 Zwecke des Schemas (die 16 der EÜR-Zuordnung können bei falscher Richtung
  ebenfalls erscheinen, z. B. `royalties` als Ausgabe; dazu `booking_commission`, `subcontractor`,
  `tax_office`, `private`, `unknown` ohne Zeile).
- **Drei Prüfungen** in „Prüfung fehlgeschlagen: {0}“ (Prüfseite): `currency` (Beträge in mehreren
  Währungen), `vat_rate` (USt weder 7 % noch 19 %), `statement_balance` (Saldo des Kontoauszugs geht
  nicht auf) erschienen als „currency“, „vat rate“, „statement balance“.
- **Zwei Prüfgründe** des Extraktors: `rate_from_row:vat_breakdown` und
  `amount_from_balance:statement_lines` erschienen als „rate from row:vat breakdown“ bzw.
  „amount from balance:statement lines“.

Geprüft und in Ordnung: Klassen, Untertypen, Felder, USt-Angaben (`VatRules`), Richtungen,
Zuordnungsarten, Protokollaktionen, die übrigen Prüfgründe und Ausschlussgründe, Warnungen. Bewusst
deutsch bleiben (D35): Zeilen und USt-Tabelle des Steuerentwurfs, Protokolldetails.

## Lösung

- 22 neue Schlüssel `Purpose<Enum-Name>`; `Display.Purpose()` bildet jeden Schemawert darauf ab.
- `CheckCurrency`, `CheckVatRate`, `CheckStatementBalance` in `Reasons.Check()`;
  `ReasonRateFromRow`, `ReasonAmountFromBalance` in `Reasons.Of()`.
- Deutsche Namen nach den Zeilenbezeichnungen der EÜR-Zuordnung `mappings/de/euer-2026.json`
  („Reparaturen und Wartung“, „Software und Lizenzen“, „Telekommunikation und Bürobedarf“,
  „Lizenz- und Urheberrechtsvergütungen“), sonst nach dem Wortlaut der Anlage EÜR
  („Fremdleistungen“, „Fahrtkosten“, „Übernachtungskosten“). Hinweis: die Zuordnung selbst ist noch
  nicht gegen die amtliche Anlage EÜR geprüft (Status `unreviewed`).
- Deutscher Begriff in Klammern (alle Sprachen außer Deutsch) nur bei steuerlich relevanten Zwecken:
  Fahrtkosten, Übernachtungskosten, Unterrichtshonorare, Gagen, Lizenz- und
  Urheberrechtsvergütungen, Vermittlungsprovision, Fremdleistungen, Sozialversicherung, Finanzamt.
  Nachgetragen in der Klammerbegriff-Tabelle von CONTRIBUTING.md.
- `private`, `mixed`, `unknown` richten sich im Genus nach dem Wort für „Zweck“ im Hinweistext der
  Sprache (it/es/hbs weiblich, ru sächlich, pl/fr männlich).
- Arabisch: Prozentangaben in `CheckVatRate` als LTR-Isolate (`\u2066 7% \u2069`); der eingesetzte
  Zweck wird wie jeder Platzhalter von `Localizer.Format` isoliert (Test vorhanden).
- Test `Every_purpose_check_and_review_reason_has_a_translated_name`: jeder Zweck hat in jeder Sprache
  einen eigenen, nicht leeren Text; auf Deutsch liest sich keine Prüfung, kein Prüfgrund, keine
  USt-Angabe und kein Zweck wie ein interner Schlüssel.

## Neue Begriffe je Sprache

Zur Prüfung durch Muttersprachler. ⁦ … ⁩ markiert LTR-Isolate.


### de

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | Instrumente |
| `PurposeAccessories` | Zubehör |
| `PurposeRepair` | Reparaturen und Wartung |
| `PurposeSheetMusic` | Noten |
| `PurposeStudioRental` | Studiomiete |
| `PurposeRehearsalRental` | Proberaummiete |
| `PurposeTravel` | Fahrtkosten |
| `PurposeAccommodation` | Übernachtungskosten |
| `PurposeTeachingIncome` | Unterrichtshonorare |
| `PurposePerformanceFee` | Gagen |
| `PurposeRoyalties` | Lizenz- und Urheberrechtsvergütungen |
| `PurposeBookingCommission` | Vermittlungsprovision |
| `PurposeSoftware` | Software und Lizenzen |
| `PurposeAdvertising` | Werbung |
| `PurposeOffice` | Telekommunikation und Bürobedarf |
| `PurposeSubcontractor` | Fremdleistungen |
| `PurposeInsurance` | Versicherungen |
| `PurposeSocialInsurance` | Sozialversicherung |
| `PurposeTaxOffice` | Zahlung an das Finanzamt |
| `PurposePrivate` | privat |
| `PurposeMixed` | gemischt |
| `PurposeUnknown` | unbekannt |
| `CheckCurrency` | Beträge in mehr als einer Währung |
| `CheckVatRate` | USt entspricht weder 7 % noch 19 % |
| `CheckStatementBalance` | Anfangssaldo + Kontoauszugszeilen ≠ Endsaldo |
| `ReasonRateFromRow` | USt-Zeile: Satz aus Netto und USt erschlossen |
| `ReasonAmountFromBalance` | Kontoauszugszeilen: Beträge aus dem laufenden Saldo berechnet |

### en

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | instruments |
| `PurposeAccessories` | accessories |
| `PurposeRepair` | repairs and maintenance |
| `PurposeSheetMusic` | sheet music |
| `PurposeStudioRental` | studio rent |
| `PurposeRehearsalRental` | rehearsal room rent |
| `PurposeTravel` | travel costs (Fahrtkosten) |
| `PurposeAccommodation` | accommodation (Übernachtungskosten) |
| `PurposeTeachingIncome` | teaching fees (Unterrichtshonorare) |
| `PurposePerformanceFee` | performance fees (Gagen) |
| `PurposeRoyalties` | royalties and licence fees (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | agency commission (Vermittlungsprovision) |
| `PurposeSoftware` | software and licences |
| `PurposeAdvertising` | advertising |
| `PurposeOffice` | telecommunications and office supplies |
| `PurposeSubcontractor` | third-party services (Fremdleistungen) |
| `PurposeInsurance` | insurance |
| `PurposeSocialInsurance` | social insurance (Sozialversicherung) |
| `PurposeTaxOffice` | payment to the tax office (Finanzamt) |
| `PurposePrivate` | private |
| `PurposeMixed` | mixed |
| `PurposeUnknown` | unknown |
| `CheckCurrency` | amounts in more than one currency |
| `CheckVatRate` | VAT matches neither 7% nor 19% |
| `CheckStatementBalance` | opening balance + statement lines ≠ closing balance |
| `ReasonRateFromRow` | VAT row: rate read by matching net and VAT |
| `ReasonAmountFromBalance` | Statement lines: amounts worked out from the running balance |

### fr

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | instruments |
| `PurposeAccessories` | accessoires |
| `PurposeRepair` | réparations et entretien |
| `PurposeSheetMusic` | partitions |
| `PurposeStudioRental` | location de studio |
| `PurposeRehearsalRental` | location de salle de répétition |
| `PurposeTravel` | frais de déplacement (Fahrtkosten) |
| `PurposeAccommodation` | frais d'hébergement (Übernachtungskosten) |
| `PurposeTeachingIncome` | honoraires d'enseignement (Unterrichtshonorare) |
| `PurposePerformanceFee` | cachets (Gagen) |
| `PurposeRoyalties` | droits d'auteur et redevances de licence (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | commission d'agence (Vermittlungsprovision) |
| `PurposeSoftware` | logiciels et licences |
| `PurposeAdvertising` | publicité |
| `PurposeOffice` | télécommunications et fournitures de bureau |
| `PurposeSubcontractor` | prestations de tiers (Fremdleistungen) |
| `PurposeInsurance` | assurances |
| `PurposeSocialInsurance` | sécurité sociale (Sozialversicherung) |
| `PurposeTaxOffice` | paiement au centre des impôts (Finanzamt) |
| `PurposePrivate` | privé |
| `PurposeMixed` | mixte |
| `PurposeUnknown` | inconnu |
| `CheckCurrency` | montants en plusieurs devises |
| `CheckVatRate` | la TVA ne correspond ni à 7 % ni à 19 % |
| `CheckStatementBalance` | solde initial + lignes de relevé ≠ solde final |
| `ReasonRateFromRow` | Ligne de TVA : taux déduit du HT et de la TVA |
| `ReasonAmountFromBalance` | Lignes de relevé : montants calculés à partir du solde courant |

### it

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | strumenti |
| `PurposeAccessories` | accessori |
| `PurposeRepair` | riparazioni e manutenzione |
| `PurposeSheetMusic` | spartiti |
| `PurposeStudioRental` | affitto dello studio |
| `PurposeRehearsalRental` | affitto della sala prove |
| `PurposeTravel` | spese di viaggio (Fahrtkosten) |
| `PurposeAccommodation` | spese di pernottamento (Übernachtungskosten) |
| `PurposeTeachingIncome` | compensi per l'insegnamento (Unterrichtshonorare) |
| `PurposePerformanceFee` | compensi per le esibizioni (Gagen) |
| `PurposeRoyalties` | diritti d'autore e di licenza (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | provvigione d'agenzia (Vermittlungsprovision) |
| `PurposeSoftware` | software e licenze |
| `PurposeAdvertising` | pubblicità |
| `PurposeOffice` | telecomunicazioni e cancelleria |
| `PurposeSubcontractor` | prestazioni di terzi (Fremdleistungen) |
| `PurposeInsurance` | assicurazioni |
| `PurposeSocialInsurance` | previdenza sociale (Sozialversicherung) |
| `PurposeTaxOffice` | pagamento all'ufficio delle imposte (Finanzamt) |
| `PurposePrivate` | privata |
| `PurposeMixed` | mista |
| `PurposeUnknown` | sconosciuta |
| `CheckCurrency` | importi in più valute |
| `CheckVatRate` | l'IVA non corrisponde né al 7% né al 19% |
| `CheckStatementBalance` | saldo iniziale + righe dell'estratto conto ≠ saldo finale |
| `ReasonRateFromRow` | Riga IVA: aliquota ricavata da netto e IVA |
| `ReasonAmountFromBalance` | Righe dell'estratto conto: importi calcolati dal saldo progressivo |

### es

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | instrumentos |
| `PurposeAccessories` | accesorios |
| `PurposeRepair` | reparaciones y mantenimiento |
| `PurposeSheetMusic` | partituras |
| `PurposeStudioRental` | alquiler de estudio |
| `PurposeRehearsalRental` | alquiler de local de ensayo |
| `PurposeTravel` | gastos de desplazamiento (Fahrtkosten) |
| `PurposeAccommodation` | gastos de alojamiento (Übernachtungskosten) |
| `PurposeTeachingIncome` | honorarios por clases (Unterrichtshonorare) |
| `PurposePerformanceFee` | cachés (Gagen) |
| `PurposeRoyalties` | derechos de autor y de licencia (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | comisión de agencia (Vermittlungsprovision) |
| `PurposeSoftware` | software y licencias |
| `PurposeAdvertising` | publicidad |
| `PurposeOffice` | telecomunicaciones y material de oficina |
| `PurposeSubcontractor` | servicios de terceros (Fremdleistungen) |
| `PurposeInsurance` | seguros |
| `PurposeSocialInsurance` | seguridad social (Sozialversicherung) |
| `PurposeTaxOffice` | pago a la oficina tributaria (Finanzamt) |
| `PurposePrivate` | privada |
| `PurposeMixed` | mixta |
| `PurposeUnknown` | desconocida |
| `CheckCurrency` | importes en más de una moneda |
| `CheckVatRate` | el IVA no corresponde ni al 7 % ni al 19 % |
| `CheckStatementBalance` | saldo inicial + líneas del extracto ≠ saldo final |
| `ReasonRateFromRow` | Línea de IVA: tipo deducido del neto y del IVA |
| `ReasonAmountFromBalance` | Líneas del extracto: importes calculados a partir del saldo acumulado |

### ru

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | инструменты |
| `PurposeAccessories` | аксессуары |
| `PurposeRepair` | ремонт и обслуживание |
| `PurposeSheetMusic` | ноты |
| `PurposeStudioRental` | аренда студии |
| `PurposeRehearsalRental` | аренда репетиционного помещения |
| `PurposeTravel` | транспортные расходы (Fahrtkosten) |
| `PurposeAccommodation` | расходы на проживание (Übernachtungskosten) |
| `PurposeTeachingIncome` | гонорары за преподавание (Unterrichtshonorare) |
| `PurposePerformanceFee` | гонорары за выступления (Gagen) |
| `PurposeRoyalties` | авторские и лицензионные вознаграждения (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | агентская комиссия (Vermittlungsprovision) |
| `PurposeSoftware` | программное обеспечение и лицензии |
| `PurposeAdvertising` | реклама |
| `PurposeOffice` | связь и канцтовары |
| `PurposeSubcontractor` | услуги сторонних исполнителей (Fremdleistungen) |
| `PurposeInsurance` | страхование |
| `PurposeSocialInsurance` | социальное страхование (Sozialversicherung) |
| `PurposeTaxOffice` | платёж в налоговую инспекцию (Finanzamt) |
| `PurposePrivate` | личное |
| `PurposeMixed` | смешанное |
| `PurposeUnknown` | неизвестное |
| `CheckCurrency` | суммы в нескольких валютах |
| `CheckVatRate` | НДС не равен ни 7 %, ни 19 % |
| `CheckStatementBalance` | входящий остаток + строки выписки ≠ исходящий остаток |
| `ReasonRateFromRow` | Строка НДС: ставка выведена из нетто и НДС |
| `ReasonAmountFromBalance` | Строки выписки: суммы рассчитаны по текущему остатку |

### pl

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | instrumenty |
| `PurposeAccessories` | akcesoria |
| `PurposeRepair` | naprawy i konserwacja |
| `PurposeSheetMusic` | nuty |
| `PurposeStudioRental` | wynajem studia |
| `PurposeRehearsalRental` | wynajem sali prób |
| `PurposeTravel` | koszty przejazdów (Fahrtkosten) |
| `PurposeAccommodation` | koszty noclegów (Übernachtungskosten) |
| `PurposeTeachingIncome` | honoraria za zajęcia (Unterrichtshonorare) |
| `PurposePerformanceFee` | honoraria za występy (Gagen) |
| `PurposeRoyalties` | wynagrodzenia autorskie i licencyjne (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | prowizja agencji (Vermittlungsprovision) |
| `PurposeSoftware` | oprogramowanie i licencje |
| `PurposeAdvertising` | reklama |
| `PurposeOffice` | telekomunikacja i artykuły biurowe |
| `PurposeSubcontractor` | usługi obce (Fremdleistungen) |
| `PurposeInsurance` | ubezpieczenia |
| `PurposeSocialInsurance` | ubezpieczenie społeczne (Sozialversicherung) |
| `PurposeTaxOffice` | płatność na rzecz urzędu skarbowego (Finanzamt) |
| `PurposePrivate` | prywatny |
| `PurposeMixed` | mieszany |
| `PurposeUnknown` | nieznany |
| `CheckCurrency` | kwoty w więcej niż jednej walucie |
| `CheckVatRate` | VAT nie odpowiada ani 7%, ani 19% |
| `CheckStatementBalance` | saldo początkowe + pozycje wyciągu ≠ saldo końcowe |
| `ReasonRateFromRow` | Wiersz VAT: stawka ustalona z kwot netto i VAT |
| `ReasonAmountFromBalance` | Pozycje wyciągu: kwoty obliczone z bieżącego salda |

### zh

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | 乐器 |
| `PurposeAccessories` | 配件 |
| `PurposeRepair` | 维修与保养 |
| `PurposeSheetMusic` | 乐谱 |
| `PurposeStudioRental` | 录音室租金 |
| `PurposeRehearsalRental` | 排练室租金 |
| `PurposeTravel` | 交通费（Fahrtkosten） |
| `PurposeAccommodation` | 住宿费（Übernachtungskosten） |
| `PurposeTeachingIncome` | 授课酬金（Unterrichtshonorare） |
| `PurposePerformanceFee` | 演出酬金（Gagen） |
| `PurposeRoyalties` | 版税与许可费（Lizenz- und Urheberrechtsvergütungen） |
| `PurposeBookingCommission` | 经纪佣金（Vermittlungsprovision） |
| `PurposeSoftware` | 软件与许可 |
| `PurposeAdvertising` | 广告 |
| `PurposeOffice` | 通信与办公用品 |
| `PurposeSubcontractor` | 外包服务（Fremdleistungen） |
| `PurposeInsurance` | 保险 |
| `PurposeSocialInsurance` | 社会保险（Sozialversicherung） |
| `PurposeTaxOffice` | 向税务局（Finanzamt）付款 |
| `PurposePrivate` | 私人 |
| `PurposeMixed` | 混合 |
| `PurposeUnknown` | 未知 |
| `CheckCurrency` | 金额涉及多种币种 |
| `CheckVatRate` | 增值税既不是 7% 也不是 19% |
| `CheckStatementBalance` | 期初余额 + 流水 ≠ 期末余额 |
| `ReasonRateFromRow` | 增值税行：税率由净额和增值税推算 |
| `ReasonAmountFromBalance` | 流水：金额由滚动余额推算 |

### ja

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | 楽器 |
| `PurposeAccessories` | 付属品 |
| `PurposeRepair` | 修理・メンテナンス |
| `PurposeSheetMusic` | 楽譜 |
| `PurposeStudioRental` | スタジオ使用料 |
| `PurposeRehearsalRental` | リハーサル室使用料 |
| `PurposeTravel` | 交通費（Fahrtkosten） |
| `PurposeAccommodation` | 宿泊費（Übernachtungskosten） |
| `PurposeTeachingIncome` | レッスン報酬（Unterrichtshonorare） |
| `PurposePerformanceFee` | 出演料（Gagen） |
| `PurposeRoyalties` | 著作権・ライセンス使用料（Lizenz- und Urheberrechtsvergütungen） |
| `PurposeBookingCommission` | 仲介手数料（Vermittlungsprovision） |
| `PurposeSoftware` | ソフトウェア・ライセンス |
| `PurposeAdvertising` | 広告 |
| `PurposeOffice` | 通信費・事務用品 |
| `PurposeSubcontractor` | 外注費（Fremdleistungen） |
| `PurposeInsurance` | 保険 |
| `PurposeSocialInsurance` | 社会保険（Sozialversicherung） |
| `PurposeTaxOffice` | 税務署（Finanzamt）への支払い |
| `PurposePrivate` | 私用 |
| `PurposeMixed` | 混在 |
| `PurposeUnknown` | 不明 |
| `CheckCurrency` | 複数の通貨の金額 |
| `CheckVatRate` | 税額が7%にも19%にも一致しません |
| `CheckStatementBalance` | 開始残高 + 取引明細 ≠ 終了残高 |
| `ReasonRateFromRow` | 税率別内訳: 税率を税抜と税額から推定 |
| `ReasonAmountFromBalance` | 取引明細: 金額を残高の推移から算出 |

### ko

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | 악기 |
| `PurposeAccessories` | 액세서리 |
| `PurposeRepair` | 수리 및 유지보수 |
| `PurposeSheetMusic` | 악보 |
| `PurposeStudioRental` | 스튜디오 임차료 |
| `PurposeRehearsalRental` | 연습실 임차료 |
| `PurposeTravel` | 교통비 (Fahrtkosten) |
| `PurposeAccommodation` | 숙박비 (Übernachtungskosten) |
| `PurposeTeachingIncome` | 레슨 사례비 (Unterrichtshonorare) |
| `PurposePerformanceFee` | 출연료 (Gagen) |
| `PurposeRoyalties` | 저작권료 및 라이선스료 (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | 에이전시 수수료 (Vermittlungsprovision) |
| `PurposeSoftware` | 소프트웨어 및 라이선스 |
| `PurposeAdvertising` | 광고 |
| `PurposeOffice` | 통신비 및 사무용품 |
| `PurposeSubcontractor` | 외주 용역 (Fremdleistungen) |
| `PurposeInsurance` | 보험 |
| `PurposeSocialInsurance` | 사회보험 (Sozialversicherung) |
| `PurposeTaxOffice` | 세무서(Finanzamt) 납부 |
| `PurposePrivate` | 개인 용도 |
| `PurposeMixed` | 혼합 |
| `PurposeUnknown` | 알 수 없음 |
| `CheckCurrency` | 여러 통화의 금액 |
| `CheckVatRate` | 부가가치세가 7%에도 19%에도 맞지 않음 |
| `CheckStatementBalance` | 기초 잔액 + 거래 항목 ≠ 기말 잔액 |
| `ReasonRateFromRow` | 부가가치세 행: 세율을 순액과 부가가치세로 추정 |
| `ReasonAmountFromBalance` | 거래 항목: 금액을 누적 잔액으로 계산 |

### hi

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | वाद्य यंत्र |
| `PurposeAccessories` | सहायक सामग्री |
| `PurposeRepair` | मरम्मत और रखरखाव |
| `PurposeSheetMusic` | शीट म्यूज़िक |
| `PurposeStudioRental` | स्टूडियो किराया |
| `PurposeRehearsalRental` | रिहर्सल कक्ष किराया |
| `PurposeTravel` | यात्रा व्यय (Fahrtkosten) |
| `PurposeAccommodation` | ठहरने का व्यय (Übernachtungskosten) |
| `PurposeTeachingIncome` | शिक्षण शुल्क (Unterrichtshonorare) |
| `PurposePerformanceFee` | परफ़ॉर्मेंस शुल्क (Gagen) |
| `PurposeRoyalties` | रॉयल्टी और लाइसेंस शुल्क (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | एजेंसी कमीशन (Vermittlungsprovision) |
| `PurposeSoftware` | सॉफ़्टवेयर और लाइसेंस |
| `PurposeAdvertising` | विज्ञापन |
| `PurposeOffice` | दूरसंचार और कार्यालय सामग्री |
| `PurposeSubcontractor` | बाहरी सेवाएँ (Fremdleistungen) |
| `PurposeInsurance` | बीमा |
| `PurposeSocialInsurance` | सामाजिक बीमा (Sozialversicherung) |
| `PurposeTaxOffice` | कर कार्यालय (Finanzamt) को भुगतान |
| `PurposePrivate` | निजी |
| `PurposeMixed` | मिश्रित |
| `PurposeUnknown` | अज्ञात |
| `CheckCurrency` | एक से अधिक मुद्राओं में राशियाँ |
| `CheckVatRate` | VAT न 7% है न 19% |
| `CheckStatementBalance` | प्रारंभिक शेष + स्टेटमेंट पंक्तियाँ ≠ अंतिम शेष |
| `ReasonRateFromRow` | VAT पंक्ति: दर शुद्ध राशि और VAT से निकाली गई |
| `ReasonAmountFromBalance` | स्टेटमेंट पंक्तियाँ: राशियाँ चालू शेष से निकाली गईं |

### tr

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | enstrümanlar |
| `PurposeAccessories` | aksesuarlar |
| `PurposeRepair` | onarım ve bakım |
| `PurposeSheetMusic` | notalar |
| `PurposeStudioRental` | stüdyo kirası |
| `PurposeRehearsalRental` | prova odası kirası |
| `PurposeTravel` | yol giderleri (Fahrtkosten) |
| `PurposeAccommodation` | konaklama giderleri (Übernachtungskosten) |
| `PurposeTeachingIncome` | ders ücretleri (Unterrichtshonorare) |
| `PurposePerformanceFee` | sahne ücretleri (Gagen) |
| `PurposeRoyalties` | telif ve lisans ücretleri (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | ajans komisyonu (Vermittlungsprovision) |
| `PurposeSoftware` | yazılım ve lisanslar |
| `PurposeAdvertising` | reklam |
| `PurposeOffice` | iletişim ve büro malzemeleri |
| `PurposeSubcontractor` | dışarıdan alınan hizmetler (Fremdleistungen) |
| `PurposeInsurance` | sigorta |
| `PurposeSocialInsurance` | sosyal sigorta (Sozialversicherung) |
| `PurposeTaxOffice` | vergi dairesine (Finanzamt) ödeme |
| `PurposePrivate` | özel |
| `PurposeMixed` | karışık |
| `PurposeUnknown` | bilinmeyen |
| `CheckCurrency` | birden fazla para biriminde tutarlar |
| `CheckVatRate` | KDV, %7 veya %19 ile uyuşmuyor |
| `CheckStatementBalance` | açılış bakiyesi + hesap özeti satırları ≠ kapanış bakiyesi |
| `ReasonRateFromRow` | KDV satırı: oran, net ve KDV tutarından çıkarıldı |
| `ReasonAmountFromBalance` | Hesap özeti satırları: tutarlar yürüyen bakiyeden hesaplandı |

### hbs

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | instrumenti |
| `PurposeAccessories` | pribor |
| `PurposeRepair` | popravci i održavanje |
| `PurposeSheetMusic` | note |
| `PurposeStudioRental` | najam studija |
| `PurposeRehearsalRental` | najam prostora za probe |
| `PurposeTravel` | putni troškovi (Fahrtkosten) |
| `PurposeAccommodation` | troškovi smještaja (Übernachtungskosten) |
| `PurposeTeachingIncome` | honorari za podučavanje (Unterrichtshonorare) |
| `PurposePerformanceFee` | honorari za nastupe (Gagen) |
| `PurposeRoyalties` | autorske i licencne naknade (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | provizija agencije (Vermittlungsprovision) |
| `PurposeSoftware` | softver i licence |
| `PurposeAdvertising` | oglašavanje |
| `PurposeOffice` | telekomunikacije i uredski materijal |
| `PurposeSubcontractor` | usluge podizvođača (Fremdleistungen) |
| `PurposeInsurance` | osiguranje |
| `PurposeSocialInsurance` | socijalno osiguranje (Sozialversicherung) |
| `PurposeTaxOffice` | uplata poreznoj upravi (Finanzamt) |
| `PurposePrivate` | privatna |
| `PurposeMixed` | mješovita |
| `PurposeUnknown` | nepoznata |
| `CheckCurrency` | iznosi u više valuta |
| `CheckVatRate` | PDV ne odgovara ni stopi od 7 % ni od 19 % |
| `CheckStatementBalance` | početno stanje + stavke izvoda ≠ završno stanje |
| `ReasonRateFromRow` | Red PDV-a: stopa izvedena iz neto iznosa i PDV-a |
| `ReasonAmountFromBalance` | Stavke izvoda: iznosi izračunati iz tekućeg stanja |

### ar

| Schlüssel | Text |
|---|---|
| `PurposeInstrument` | آلات موسيقية |
| `PurposeAccessories` | ملحقات |
| `PurposeRepair` | إصلاح وصيانة |
| `PurposeSheetMusic` | نوتات موسيقية |
| `PurposeStudioRental` | إيجار استوديو |
| `PurposeRehearsalRental` | إيجار قاعة تمارين |
| `PurposeTravel` | تكاليف التنقل (Fahrtkosten) |
| `PurposeAccommodation` | تكاليف الإقامة (Übernachtungskosten) |
| `PurposeTeachingIncome` | أتعاب التدريس (Unterrichtshonorare) |
| `PurposePerformanceFee` | أجور الأداء الفني (Gagen) |
| `PurposeRoyalties` | عوائد حقوق المؤلف ورسوم الترخيص (Lizenz- und Urheberrechtsvergütungen) |
| `PurposeBookingCommission` | عمولة الوكالة (Vermittlungsprovision) |
| `PurposeSoftware` | برمجيات وتراخيص |
| `PurposeAdvertising` | إعلان |
| `PurposeOffice` | اتصالات ولوازم مكتبية |
| `PurposeSubcontractor` | خدمات من أطراف أخرى (Fremdleistungen) |
| `PurposeInsurance` | تأمين |
| `PurposeSocialInsurance` | الضمان الاجتماعي (Sozialversicherung) |
| `PurposeTaxOffice` | دفعة إلى مكتب الضرائب (Finanzamt) |
| `PurposePrivate` | شخصي |
| `PurposeMixed` | مختلط |
| `PurposeUnknown` | غير معروف |
| `CheckCurrency` | مبالغ بأكثر من عملة |
| `CheckVatRate` | الضريبة لا تساوي ⁦7%⁩ ولا ⁦19%⁩ |
| `CheckStatementBalance` | الرصيد الافتتاحي + حركات الكشف ≠ الرصيد الختامي |
| `ReasonRateFromRow` | سطر ضريبي: النسبة مستنتجة من الصافي والضريبة |
| `ReasonAmountFromBalance` | حركات الكشف: المبالغ محسوبة من الرصيد الجاري |

## Offene Punkte

- Die Übersetzungen der 12 weiteren Sprachen stammen von einem Modell, nicht von Muttersprachlern;
  besonders hi, ko, ja, ar und hbs sollten gegengelesen werden.
- Die deutschen Namen folgen der ungeprüften EÜR-Zuordnung; ändert eine Steuerberaterin die
  Zeilenbezeichnungen, sollten die Zwecknamen nachziehen.

