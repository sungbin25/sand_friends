# 회귀 테스트

Unity CLI(`unity command script eval`)로 열린 에디터에서 실행하는 C# 스크립트입니다.
`Assets/` 밖에 있어서 게임 빌드에는 들어가지 않습니다.

## 실행

에디터에서 프로젝트를 열고 Home 장면을 연 뒤:

```bash
bash AgentScripts/Tests/run_tests.sh          # 전부 (15분쯤)
bash AgentScripts/Tests/run_tests.sh play     # 플레이 모드 묶음만
bash AgentScripts/Tests/run_tests.sh save     # 저장 묶음만
bash AgentScripts/Tests/run_tests.sh Album    # 하나만
```

각 묶음은 `pass=N fail=M`과 실패한 항목(`FAIL ...`)을 출력합니다.

## 묶음

| 파일 | 다루는 것 |
|---|---|
| SetsCheck | 가구 세트 6종: 데이터·그림 크기, 세트 보너스, 완성 알림, 상점 세트 탭, 벽지·바닥 |
| SettingsCheck | 설정 화면, 소리·진동·절전 저장, 확인 창, 초기화, 타이틀로 |
| DailyCheck | 출석 도장, 오늘의 부탁, 별 재화, 날짜 넘김 |
| PrologueCheck | 첫날 프롤로그 타임라인·건너뛰기 |
| AlbumCheck | 앨범 해금 조건, 찰칵 연출, 숨은 모래알 |
| RoomCheck | 먼지, 방 점수, 오프라인 보상 |
| TouchCheck | 친구 터치 반응 |
| Phase2Check | 꾸미기 모드, 길찾기 |
| AffectionCheck | 호감도 단계 |
| FeatureCheck | 상점·인벤토리·UI 전반 |
| DustCheck | 먼지 쌓임·치우기 |
| GiftCheck | 선물 사기·주기 |
| GrabCheck | 친구 붙잡기 |
| SaveCheckA/B/C, SaveAgeFile | 저장·불러오기, 깨진 파일 복구 |
| PrologueSaveCheck | 새 게임과 프롤로그 저장 규칙 (저장을 켠 상태) |

## 도구 (`Tools/`)

- `SaveUtil.cs`: `"MODE"`를 enable / clear / break / disable로 바꿔 실행. 플레이 모드 묶음은 저장을 끈 상태로 돌린다.
- `SaveScenes.cs`, `PsFix.cs`: `BuildPrototype.All`로 장면을 다시 만들기 전후에 실행.
