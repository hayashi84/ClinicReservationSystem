# 主な修正ファイルと確認事項

- `Models/AppUser.cs`, `Services/AccountService.cs`, `Controllers/AccountController.cs`, `Views/Account/*`, `Program.cs`: 患者登録、患者ごとのID・パスワードハッシュ、スタッフ専用ユーザー、Cookie認証、ログイン制限、パスワードをコードから分離
- `Infrastructure/ClinicClock.cs`, `Infrastructure/BookingRules.cs`: 日本時間、当日含む3日間、30分単位、土日休診、変更申請6:00期限
- `Infrastructure/DatabaseLocks.cs`, `Services/ReservationService.cs`: 同時予約の3件超過防止、本人の同時刻重複拒否、満員検証、キャンセルと申請取り下げ
- `Models/ChangeRequest.cs`, `Services/ChangeRequestService.cs`, `Controllers/ReservationController.cs`, `Views/Reservation/*`: 診療科・日時を含む申請、承認・却下・取り下げ、確認ダイアログ、予約・申請・履歴の分離
- `Models/ClinicClosure.cs`, `Models/Department.cs`, `Models/WaitTime.cs`, `Controllers/StaffController.cs`, `Views/Staff/*`: 診療科ごとの時間と受付停止、スタッフ入力待ち時間、休診日設定、予約一覧、申請履歴
- `Data/ClinicDbContext.cs`, `Data/DbInitializer.cs`: 新DB項目（患者アカウント、申請先、休診など）、既存初期データの引き継ぎ、旧形式変更申請の移行
- `Migrations/20260826160000_InitialCreate.cs`, `Migrations/ClinicDbContextModelSnapshot.cs`: 旧初期Migrationの識別と既存の日時型を整合（既存DBの履歴IDを維持）

**意図的に残した運用上の制約**
- 日本の祝日は外部カレンダーからの自動取得なし。スタッフが休診を登録する。
- スタッフの操作結果を患者へメールで通知する処理は未実装。
- 本番のユーザー認証はメール確認・パスワードリセット・多要素認証等を追加検討する。
- 実在の患者向け正式運用・外部URLへのデプロイまでは行っていない。
- ローカル環境に.NET SDKがないため、生成コードを実コンパイルしたとは主張しない。
