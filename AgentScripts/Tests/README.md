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
| InteractionCheck | 친구끼리 장면(A·B단계): 장면 데이터·포즈, 친구 사이 친밀도(단계·하루 상한·저장), 조건 판정, 모이기→말풍선 차례→결과, 단짝 대사, 거절, 잡으면 취소, 가구 짝 장면(같이 앉으면 저절로·한 번만 굴림·사용 시간 멈춤/재개·잠꼬대), 흔들의자 양보(앉은 친구는 그대로), 할 일 고르기의 장면 후보(점수·끊어도 되는 상대·빈도 상한·같은 쌍 연속 금지), 지나가며 인사, 꺼져 있던 동안은 오르지 않음, D단계(작은 음악회, 잘 자·좋은 아침, 새 가구 구경, 다 같이 청소, 창밖 구경, 스탠드 켜기·끄기). 4배 빨리 감기 |
| WallBondCheck | 이벤트 포즈 16장(캐릭터에 있음·서기와 같은 키·장면이 씀·창밖 뒷모습 유지), 벽등 6종(벽 어디에나·벽 밖 거절·창문/다른 벽등과 안 겹침·바닥 칸을 막지 않음·바닥 가구 수와 따로·꾸미기에서 꺼내기/취소·어두워지면 저절로 켜짐), 친구 화면 '우리 사이' 관계도(칩 3개·하트 수·단계 이름·겹침 없음)와 친구 카드 하트 줄, 단계 오름 알림·하트 |
| TimeCheck | 시간대·창문: 시각→시간대(넘어가기), 방 조명(따뜻한 색·시간대별 밝기), 창밖 풍경, 창문 5종·점수·저장, 꾸미기 창문 탭, 시간 표시, 어두워지면 저절로 켜지는 스탠드(페이드·방을 데움) |
| SortCheck | 앞뒤 정렬: 화면 아래일수록 앞 (의자 뒤에 선 친구는 가려짐), 앉은 친구는 그 가구 바로 앞, 바닥 가구는 맨 아래, 들린 친구는 맨 위 |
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
