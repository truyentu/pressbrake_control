# Chọn nền tảng HMI và lập implementation plan — plan-product-integration

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: RESEARCH_DESIGN. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP24](drafts/v0.1/gap18-42/GAP-24.md). Không là kết quả thực hiện sản phẩm/máy.

## Cấu trúc và giao diện đề xuất

Các đường dẫn dưới tính từ E:/DEV_CONTEXT_PROJECTs/pressbrake;đây là file **sẽ tạo sau duyệt**,chưa là source app có thật:

| Thành phần | File chính | Trách nhiệm |
|---|---|---|
| Domain | src/Pressbrake.Domain/Part.cs,Revisions.cs,Snapshots.cs | Identity,nominal/correction,immutable snapshot,invalidation |
| Application | src/Pressbrake.Application/OwnerRegistry.cs,Router.cs,OperationJournal.cs | Caller/dirty guard,commands/receipts/idempotency |
| Calculation | src/Pressbrake.Calculation/CalibrationTable.cs,Correction.cs,StepExpand.cs | Pure bounded computation and provenance |
| Storage | src/Pressbrake.Storage.Sqlite/Store.cs,Migrations/001.sql | CAS,committed objects/index/operation/audit in one transaction |
| Transport | src/Pressbrake.Transport.Contracts/Envelope.cs;src/Pressbrake.Transport.Fake/FakeTransport.cs | Typed evidence;fake cannot open device/network |
| HMI | src/Pressbrake.Hmi.Wpf/App.xaml,Shell.xaml,Views/,Resources/Strings.vi.resx,Strings.en.resx | Active-baseline UI and input semantics |
| Tests | tests/Pressbrake.Domain.Tests/,Calculation.Tests/,Storage.Tests/,Integration.Tests/ | Named test cases and evidence below |

`Directory.Build.props` will target `net10.0` for pure libraries and `net10.0-windows` with`UseWPF=true` for HMI. App supports only`--transport=fake` until an independently reviewed live adapter exists. `Pressbrake.slnx` will list all projects;`global.json` pins exact supported SDK observed after installation;`packages.lock.json` pins restored package versions. These files are not generated now with an invented SDK version.

```csharp
public sealed record Binding(string Machine,string Profile,string Session,string Boot);
public sealed record RequestKey(string Token,Binding Binding,long InputRevision,string ModelRevision,string DatasetRevision);
public enum Outcome { Requested,Committed,NotCommitted,Unknown,Error }
public sealed record Receipt(RequestKey Key,Outcome Outcome,long ExpectedRevision,long? NewRevision,string Digest);
public interface IOperationStore {
    Task<Receipt> CommitAsync(RequestKey key,long expectedRevision,string digest,string canonicalPayload,CancellationToken ct);
    Task<Receipt?> InspectAsync(string token,CancellationToken ct);
}
```

### Phân rã thực hiện sau duyệt

- [ ] P01 Toolchain:ghi`dotnet --info`,pin supportedSDK10 và Desktop target pack;nuget restore chỉ sau cho phép network/install. `dotnet new sln -n Pressbrake`,classlibs cho6 component,WPF app vàxUnit projects theo bảng. `dotnet sln Pressbrake.slnx add` cáccsproj;build dự kiến0error. Không dùng SDK8 để báo đãbuildNET10.
- [ ] P02 Domain RED:`InsertFreshIdNoMeasurement`,`SnapshotUpdateInvalidatesAffectedOnly`,`LanguageDoesNotReviseInput`,`DeletedBendReturnSelectsNearest`;implement aggregates/invalidation rồi chạy `dotnet test tests/Pressbrake.Domain.Tests/Pressbrake.Domain.Tests.csproj`.
- [ ] P03 Calculation RED:`MonotoneEndpoints`,`NoExtrapolation`,`MissingDataset`,`InverseRoundTrip`,`CorrectionConsumedOnce`,`StepNoPartialPublish`. Port formulas và golden cases ở calculation-reference-cases.json;run Calculation.Tests trước UI.
- [ ] P04 Storage RED:`CasConflictKeepsOriginal`,`SameOpSameDigestReturnsReceipt`,`SameOpDifferentDigestRejected`,`ReceiptLostInspectCommitted`,`ReopenAfterCommit`,`CrashBeforeCommitOldRevision`;writeStore/001.sql rồi chạyStorage.Tests với temporary private DB. Inject process termination vào testworker,không cắt điện máy.
- [ ] P05 Router/Auth RED:`ChildCancelRetainsCallerRaw`,`ForeignOwnerCannotDiscard`,`RevokedRoleBeforeCommit`,`UnknownOperationSurvivesPageClose`;implement ownership and operation service;không chỉdisable nút.
- [ ] P06 HMI:port từng view đúng active manifest;custom keypad theoC37;resourceVIEN;render1280x800 vàDPI100/125/150%,cácprofile. So screenshot với approved baseline vàgán intentionaldelta khi có;không sửa ảnh chốt.
- [ ] P07 File adapters:stage schema/whitelist/exact-ID/import conflict,configBackup riêng;tests`NoRuntimeInExport`,`ReferenceProtectedOverwrite`,`UnknownCannotBlindRetry`,`DxfInvalidUnitsKeepsOriginal`. RealDXF subset/parser được chọn bằng nguồn chính thức trước khi thêm package.
- [ ] P08 Event/Simulation:nối canonical event cursor và cycle state theo task26;tests`AckIsNotCauseClear`,`CompletedCycleExactlyOnce`,`StopRequestIsNotStopped`,`QueueGapVisible`,`WrongBootIgnored`. Fake mode không có endpoint/DLLloader.
- [ ] P09 Offline acceptance:run reconciledAT01–60+DX18–42,record per-case build/data/runtime/artifact hashes. Restart app kiểm saved IDs/snapshots/op reconciliation;panel spike kiểm touch,font,persistence riêng.

Lệnh sau khi source/toolchain tồn tại:`dotnet restore Pressbrake.slnx --locked-mode`;`dotnet build Pressbrake.slnx -c Release --no-restore`;`dotnet test Pressbrake.slnx -c Release --no-build`;`dotnet publish src/Pressbrake.Hmi.Wpf/Pressbrake.Hmi.Wpf.csproj -c Release -r win-x64 --self-contained true`;launch offline artifact bằng`--transport=fake` dưới quy tắc GUI hiện hành. Restore đầu tiên tạo lock trước khi bật locked-mode trong CI. Hiện tất cả lệnh product làNOT_RUN vì mới là plan.

### Transaction và rollback

`objects(id,revision,payload,digest)` và`operations(token PRIMARY KEY,requestDigest,state,expectedRevision,newRevision,resultDigest)` cùng`audit` được commit trong một SQLite transaction. BEGINIMMEDIATE→checkauth/expectedrevision/existingtoken→writepayload+index+audit+receipt→COMMIT→readback. Duplicate token khácdigest từ chối. Timeout sauCOMMIT→Inspect,không replay blindly. Migration trước ghi tạo recoverycopy vàchỉ đổi schema sau verification;failed migration mở lại oldstore read-only,không xóa journal. Filesystem powerloss cầnpanel evidence;[SQLite](https://sqlite.org/atomiccommit.html) chỉ là cơ sở thiết kế.

## Quy tắc trình duyệt

### G24-R01 · Panel proposal

Propose Beckhoff CP2713-0030,12.1inch1280x800,multi-touch,Windows11 IoT Enterprise2024 LTSC option;8GB RAM option. No purchase or board/controller compatibility is implied by display specifications.

### G24-R02 · Alternatives

Compare CP2713-0010 Windows10IoT option and Weintek cMT2128X/EasyBuilder against code-authoring,custom engine,Unicode,storage,simulator and controller requirements. Dedicated HMI product does not prove arbitrary.NET/DLL deployment support.

### G24-R03 · Runtime proposal

Propose C#/WPF on supported.NET10 LTS,win-x64. WPF/XAML resources own VI/EN and custom keypad semantics;domain/calculation assemblies remain UI-independent. Framework choice is proposed for this bundle,not inherited from HTML drafts.

### G24-R04 · Toolchain gate

Observed host SDK is8.0.303 with desktop runtimes through8.0.34;no.NET10 SDK. Install/pin supported.NET10 SDK and restore packages only in later authorized implementation. Product build/simulator/touch tests are NOT_RUN.

### G24-R05 · Compatibility spike

Before full app verify panel OS/runtime,touch/capture,DPI/font Vietnamese,transaction persistence,powerloss procedure and allowed fake-transport integration. Vendor DLL ABI/calling convention/bitness must match verified header/binary;use isolated bridge if needed.

### G24-R06 · Lifecycle and licensing

Deployment is self-contained offline with version/manifest/migration/rollback evidence. OS/editor/runtime/package licences,device sizing and lifecycle must be checked for the actual order. No runtime timing claim for real-time motion control.

## Hợp đồng dữ liệu

panelModel, osEdition, displayPixels, touchType, runtimeTFM, sdkProbe, ABIStatus, licenseStatus. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có nền tảng và công cụ được xác nhận đủ yêu cầu trước khi tạo source app.
- Implementation plan có đường dẫn/lệnh cụ thể từ môi trường thật, không chọn framework chỉ vì draft dùng HTML.

Dependency: PB-GAP-18, PB-GAP-19. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.
