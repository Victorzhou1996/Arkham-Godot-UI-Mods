# 开发版 Mod 构造器速查

从规则核心 `authorSchema` v1 生成，收录 655 个 [Message](#message)、485 个 [ModifierType](#modifiertype)，另附 19 类子消息共 233 项。

按 Ctrl+F 搜索英文构造器名。表中列的是静态声明，包含内部流程、旁白及兼容旧档的类型。实际可用性取决于当前核心的解码、卡种、时机、目标和绑定变量。即使能解码，也可能没有对应处理者或需要额外上下文。请在开发版实测。

## 读表方法

- JSON 步骤的 `push` 接受一个 Message，Wasm 的 `pushJson` 接受 Message 数组。JSON 的 `_modifiers[].modifiers` 与 Wasm 的 `modifierJson` 使用 ModifierType 数组。参见[同卡调用说明](MOD-JSON-WASM.md)。
- 每个对象都带区分大小写的 `tag`。位置参数只有一个时直接放进 `contents`，多个时按表列顺序放进数组。中文括号内的提示无需写进 JSON。同级字段按 `字段名 :: 类型` 显示，键与 `tag` 并列。
- `Int` 用整数，`Bool` 用 true 或 false，`Text` 用字符串，`[T]` 用数组，`Maybe T` 通常接受 null，元组如 `(,) A B` 通常写成数组。嵌套类型可能使用专门的编码，表中类型名不能直接当参数值。
- 示例中的 `$iid` 和 `$source` 需要由能力环境绑定。`Message` 和 `ModifierType` 均有自定义解码分支，表格展示常规格式，特殊情况如 `PlaceDoomOnAgenda`、`CanPlayUnderControlOf` 应核对对应的 FromJSON 实现。

```json
{"tag":"TakeResources","contents":["$iid",2,"$source",false]}
```

```json
{"tag":"SkillModifier","skillType":"SkillCombat","value":1}
```

此表依据 1.0.4 核心 f7f8304f 的 authorSchema 生成。具体规则由对应版本的核心执行。

## Message

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `AbilityPrevented` | contents 数组 | `InvestigatorId`，`Ability`，`Source` |
| `AchievementProgress` | contents 数组 | `Achievement`，`[Text]` |
| `AchievementProgressBy` | contents 数组 | `InvestigatorId`，`Achievement`，`[Text]` |
| `ActionCannotBeUndone` | 仅 tag | — |
| `ActivateSeal` | contents | `SealKind` |
| `AddAct` | contents 数组 | `Int`，`Card` |
| `AddAgenda` | contents 数组 | `Int`，`Card` |
| `AddCampaignCardToDeck` | contents 数组 | `InvestigatorId`，`ShuffleIn`，`Card` |
| `AddCampaignModifiersForAll` | contents | `[ModifierType]` |
| `AddCardEntity` | contents 数组 | `UUID`，`Card` |
| `AddCardToScenarioDeck` | contents 数组 | `ScenarioDeckKey`，`Card` |
| `AddChaosTokenWith` | contents | `AddChaosTokenDetails` |
| `AddDeckBuildingAdjustment` | contents 数组 | `InvestigatorId`，`DeckBuildingAdjustment` |
| `AddDirectConnection` | contents 数组 | `LocationId`，`LocationId` |
| `AddFocusedToHand` | contents 数组 | `InvestigatorId`，`Target`，`Zone`，`CardId` |
| `AddFocusedToTopOfDeck` | contents 数组 | `InvestigatorId`，`Target`，`CardId` |
| `AddSlot` | contents 数组 | `InvestigatorId`，`SlotType`，`Slot` |
| `AddSubscriber` | contents | `Target` |
| `AddToDiscard` | contents 数组 | `InvestigatorId`，`PlayerCard` |
| `AddToEncounterDiscard` | contents | `EncounterCard` |
| `AddToHand` | contents 数组 | `InvestigatorId`，`[Card]` |
| `AddToScenarioDeck` | contents 数组 | `ScenarioDeckKey`，`Target` |
| `AddToSpecificEncounterDiscard` | contents 数组 | `ScenarioEncounterDeckKey`，`EncounterCard` |
| `AddToVictory` | contents 数组 | `Maybe InvestigatorId`，`Target` |
| `AddUses` | contents 数组 | `Source`，`AssetId`，`UseType`，`Int` |
| `AdditionalCostPaid` | contents 数组 | `InvestigatorId`，`Source`，`Cost` |
| `AdditionalHealHorror` | contents 数组 | `Target`，`Source`，`Int` |
| `AdvanceAct` | contents 数组 | `ActId`，`Source`，`AdvancementMethod` |
| `AdvanceActDeck` | contents 数组 | `Int`，`Source` |
| `AdvanceAgendaBy` | contents 数组 | `AgendaId`，`AgendaAdvancementMethod` |
| `AdvanceAgendaDeck` | contents 数组 | `Int`，`Source` |
| `AdvanceAgendaIfThresholdSatisfied` | 仅 tag | — |
| `AdvanceCurrentAgenda` | 仅 tag | — |
| `AdvanceToAct` | contents 数组 | `Int`，`CardDef`，`ActSide`，`Source` |
| `AdvanceToAgenda` | contents 数组 | `Int`，`CardDef`，`AgendaSide`，`Source` |
| `After` | contents | `Message` |
| `AfterRevelation` | contents 数组 | `InvestigatorId`，`TreacheryId` |
| `Again` | contents | `Message` |
| `AllCheckHandSize` | 仅 tag | — |
| `AllDrawCardAndResource` | 仅 tag | — |
| `AllDrawEncounterCard` | 仅 tag | — |
| `AllInvestigatorsResigned` | 仅 tag | — |
| `AllRandomDiscard` | contents 数组 | `Source`，`CardMatcher` |
| `ApplyDeckOverlay` | contents 数组 | `InvestigatorId`，`DeckOverlay` |
| `ApplyFloodLevel` | contents 数组 | `LocationId`，`FloodLevel` |
| `ApplyHealing` | contents | `Source` |
| `Ask` | contents 数组 | `PlayerId`，`Question Message` |
| `AskCollection` | contents 数组 | `InvestigatorId`，`Source`，`[CardCode]` |
| `AskMap` | contents | `Map PlayerId Question Message` |
| `AskPlayer` | contents | `Message` |
| `AssignAssetDamageDeferred` | contents 数组 | `AssetId`，`Source`，`Int`，`Int` |
| `AssignAssetDamageWithCheck` | contents 数组 | `AssetId`，`Source`，`Int`，`Int`，`Bool` |
| `AssignDamage` | contents 数组 | `Target`，`Source` |
| `AssignedDamage` | contents 数组 | `Target`，`Source`，`Int`，`Int` |
| `AssignedHealing` | contents | `Target` |
| `AttachAsset` | contents 数组 | `AssetId`，`Target` |
| `AttachEvent` | contents 数组 | `EventId`，`Target` |
| `AttachStoryTreacheryTo` | contents 数组 | `TreacheryId`，`Card`，`Target` |
| `BecomeHomunculus` | contents | `InvestigatorId` |
| `BecomeShatteredSelf` | contents | `InvestigatorId` |
| `BecomeYithian` | contents | `InvestigatorId` |
| `Begin` | contents | `Phase` |
| `BeginAction` | 仅 tag | — |
| `BeginGame` | 仅 tag | — |
| `BeginRound` | 仅 tag | — |
| `BeginRoundWindow` | 仅 tag | — |
| `BeginSimultaneousAsk` | contents 数组 | `BatchId`，`JoinPolicy`，`Map PlayerId Question Message`，`[Message]` |
| `BeginTrade` | contents 数组 | `InvestigatorId`，`Source`，`Target`，`[InvestigatorId]` |
| `BeginTurn` | contents | `InvestigatorId` |
| `Blanked` | contents | `Message` |
| `CampaignSpecific` | contents 数组 | `Text`，`Value` |
| `CampaignStep` | contents | `CampaignStep` |
| `CancelAssetDamage` | contents 数组 | `AssetId`，`Source`，`Int` |
| `CancelAssignedDamage` | contents 数组 | `Target`，`Int`，`Int` |
| `CancelBatch` | contents | `BatchId` |
| `CancelCost` | contents | `ActiveCostId` |
| `CancelCostPayment` | contents | `ActiveCostId` |
| `CancelDamage` | contents 数组 | `InvestigatorId`，`Int` |
| `CancelDefeat` | contents | `Target` |
| `CancelEachNext` | contents 数组 | `Maybe CardId`，`Source`，`[MessageType]` |
| `CancelSkillEffects` | 仅 tag | — |
| `CancelSurge` | contents | `Source` |
| `CardEnteredPlay` | contents 数组 | `InvestigatorId`，`Card` |
| `CardIsEnteringPlay` | contents 数组 | `InvestigatorId`，`Card` |
| `ChangeSpawnTo` | contents 数组 | `EnemyId`，`LocationId` |
| `ChaosBagMessage` | contents | `ChaosBagMessage` |
| `ChatMessage` | contents 数组 | `InvestigatorId`，`Maybe Text`，`Text` |
| `CheckAdditionalActionCosts` | contents 数组 | `InvestigatorId`，`Target`，`Action`，`[Message]` |
| `CheckAdditionalCommitCosts` | contents 数组 | `InvestigatorId`，`[Card]` |
| `CheckAdditionalCosts` | contents | `ActiveCostId` |
| `CheckAllAdditionalCommitCosts` | 仅 tag | — |
| `CheckAttackOfOpportunity` | contents 数组 | `InvestigatorId`，`Bool`（is fast），`Maybe EnemyMatcher`（only from） |
| `CheckDestiny` | 仅 tag | — |
| `CheckForRemainingInvestigators` | 仅 tag | — |
| `CheckHandSize` | contents | `InvestigatorId` |
| `CheckTrauma` | contents | `InvestigatorId` |
| `CheckWindows` | contents | `[Window]` |
| `ChooseAndDiscardAsset` | contents 数组 | `InvestigatorId`，`Source`，`AssetMatcher` |
| `ChooseEndTurn` | contents | `InvestigatorId` |
| `ChooseFrom` | contents 数组 | `InvestigatorId`，`Choose` |
| `ChooseLeadInvestigator` | 仅 tag | — |
| `ChooseOneRewardByEachPlayer` | contents 数组 | `[CardDef]`，`[InvestigatorId]` |
| `ChoosePlayer` | contents 数组 | `InvestigatorId`，`ChoosePlayerChoice` |
| `ChoosePlayerOrder` | contents 数组 | `InvestigatorId`，`[InvestigatorId]`，`[InvestigatorId]` |
| `ChooseRandomLocation` | contents 数组 | `Target`，`[LocationId]` |
| `ChooseTurnPlayer` | 仅 tag | — |
| `ChoosingDecks` | 仅 tag | — |
| `ChoseCards` | contents 数组 | `InvestigatorId`，`Chosen` |
| `ChoseEnemy` | contents 数组 | `SkillTestId`，`InvestigatorId`，`Source`，`EnemyId` |
| `ChoseTarget` | contents | `Target` |
| `ChosenRandomLocation` | contents 数组 | `Target`，`LocationId` |
| `ClearAbilityUse` | contents | `AbilityRef` |
| `ClearInvestigators` | 仅 tag | — |
| `ClearQueue` | 仅 tag | — |
| `ClearUI` | 仅 tag | — |
| `CloseLogBlock` | contents | `Text` |
| `ClueMessage` | contents | `ClueMessage` |
| `Committed` | contents 数组 | `InvestigatorId`，`Message` |
| `Continue` | contents | `Text` |
| `CreateAssetAt` | contents 数组 | `AssetId`，`Card`，`Placement` |
| `CreateCard` | contents 数组 | `CardId`，`CardCode` |
| `CreateChaosTokenEffect` | contents 数组 | `EffectMetadata Message`，`Source`，`ChaosToken` |
| `CreateChaosTokenValueEffect` | contents 数组 | `SkillTestId`，`Int`，`Source`，`Target` |
| `CreateConcealedCard` | contents | `ConcealedCard` |
| `CreateEffect` | contents | `EffectBuilder` |
| `CreateEndOfRoundEffect` | contents 数组 | `Source`，`[Message]` |
| `CreateEndOfTurnEffect` | contents 数组 | `Source`，`InvestigatorId`，`[Message]` |
| `CreateEnemy` | contents | `EnemyCreation Message` |
| `CreateEventAt` | contents 数组 | `InvestigatorId`，`Card`，`Placement` |
| `CreateInBonded` | contents 数组 | `InvestigatorId`，`CardCode` |
| `CreateOnFailedByEffect` | contents 数组 | `SkillTestId`，`ValueMatcher`，`Source`，`Target`，`[Message]` |
| `CreateOnNextTurnEffect` | contents 数组 | `Source`，`InvestigatorId`，`[Message]` |
| `CreateOnRevealChaosTokenEffect` | contents 数组 | `SkillTestId`，`ChaosTokenMatcher`，`Source`，`Target`，`[Message]` |
| `CreateOnSucceedByEffect` | contents 数组 | `SkillTestId`，`ValueMatcher`，`Source`，`Target`，`[Message]` |
| `CreateScarletKeyAt` | contents 数组 | `Card`，`Placement` |
| `CreateSkill` | contents 数组 | `SkillId`，`Card`，`InvestigatorId`，`Placement` |
| `CreateStoryAssetAtLocationMatching` | contents 数组 | `Card`，`LocationMatcher` |
| `CreateTreacheryAt` | contents 数组 | `TreacheryId`，`Card`，`Placement` |
| `CreateWeaknessInThreatArea` | contents 数组 | `Card`，`InvestigatorId` |
| `CreateWindowModifierEffect` | contents 数组 | `EffectWindow`，`EffectMetadata Message`，`Source`，`Target` |
| `CreatedCost` | contents | `ActiveCostId` |
| `CreatedEffect` | contents 数组 | `EffectId`，`Maybe EffectMetadata Message`，`Source`，`Target` |
| `CreatedEnemyAt` | contents 数组 | `EnemyId`，`LocationId`，`Target` |
| `CrossOutRecord` | contents | `CampaignLogKey` |
| `CrossOutRecordSetEntries` | contents 数组 | `CampaignLogKey`，`[SomeRecorded]` |
| `DamageMessage` | contents | `DamageMessage` |
| `DealAssetDamageWithCheck` | contents 数组 | `AssetId`，`Source`，`Int`，`Int`，`Bool` |
| `DealAssetDirectDamage` | contents 数组 | `AssetId`，`Source`，`Int`，`Int` |
| `DebugAddToCampaignDeck` | contents 数组 | `InvestigatorId`，`CardId` |
| `DebugAddToEncounterDeck` | contents 数组 | `DeckSignifier`，`CardId` |
| `DebugAddToHand` | contents 数组 | `InvestigatorId`，`CardId` |
| `DebugBeginSkillTest` | contents | `DebugSkillTestSpec` |
| `DebugCustomize` | contents 数组 | `InvestigatorId`，`CardId` |
| `DebugIncreaseCustomization` | contents 数组 | `InvestigatorId`，`CardCode`，`Customization`，`[CustomizationChoice]` |
| `DebugMoveCard` | contents 数组 | `CardId`，`DebugCardDestination` |
| `DebugPlaceCard` | contents 数组 | `InvestigatorId`，`CardId` |
| `DebugRegisterCustomCard` | contents | `CustomCard` |
| `DebugRemoveCustomCard` | contents | `CardCode` |
| `DebugSealChaosToken` | contents 数组 | `ChaosTokenId`，`Target` |
| `DeckHasNoCards` | contents 数组 | `InvestigatorId`，`Maybe Target` |
| `DecreaseFloodLevel` | contents | `LocationId` |
| `DecrementRecordCount` | contents 数组 | `CampaignLogKey`，`Int` |
| `DefeatMessage` | contents | `DefeatMessage` |
| `DeferPastSimultaneousAsk` | contents 数组 | `PlayerId`，`[Message]` |
| `DisableEffect` | contents | `EffectId` |
| `Discard` | contents 数组 | `Maybe InvestigatorId`，`Source`，`Target` |
| `DiscardCard` | contents 数组 | `InvestigatorId`，`Source`，`CardId` |
| `DiscardFromHand` | contents | `HandDiscard Message` |
| `DiscardHand` | contents 数组 | `InvestigatorId`，`Source` |
| `DiscardTopOfDeck` | contents 数组 | `InvestigatorId`，`Int`，`Source`，`Maybe Target` |
| `DiscardTopOfEncounterDeck` | contents 数组 | `InvestigatorId`，`Int`，`Source`，`Maybe Target` |
| `DiscardTopOfEncounterDeckWithDiscardedCards` | contents 数组 | `InvestigatorId`，`Int`，`Source`，`Maybe Target`，`[EncounterCard]` |
| `DiscardUntilFirst` | contents 数组 | `InvestigatorId`，`Source`，`DeckSignifier`，`ExtendedCardMatcher` |
| `DiscardUntilN` | contents 数组 | `Int`，`InvestigatorId`，`Source`，`Target`，`DeckSignifier`，`ExtendedCardMatcher` |
| `Discarded` | contents 数组 | `Target`，`Source`，`Card` |
| `DiscardedCard` | contents | `CardId` |
| `DiscardedCards` | contents 数组 | `InvestigatorId`，`Source`，`Target`，`[Card]` |
| `DiscardedCost` | contents | `Target` |
| `DiscardedTopOfDeck` | contents 数组 | `InvestigatorId`，`[PlayerCard]`，`Source`，`Target` |
| `DiscardedTopOfEncounterDeck` | contents 数组 | `InvestigatorId`，`[EncounterCard]`，`Source`，`Target` |
| `DiscoverClues` | contents 数组 | `InvestigatorId`，`Discover` |
| `Do` | contents | `Message` |
| `DoBatch` | contents 数组 | `BatchId`，`Message` |
| `DoDrawCards` | contents | `InvestigatorId` |
| `DoNotCountUseTowardsAbilityLimit` | contents 数组 | `InvestigatorId`，`Ability` |
| `DoStep` | contents 数组 | `Int`，`Message` |
| `DoneChoosingDecks` | 仅 tag | — |
| `DoneDiscarding` | contents | `InvestigatorId` |
| `DoneUpgradingDecks` | 仅 tag | — |
| `DoomMessage` | contents | `DoomMessage` |
| `DrawAndChooseTarot` | contents 数组 | `InvestigatorId`，`TarotCardFacing`，`Int` |
| `DrawAnotherChaosToken` | contents | `InvestigatorId` |
| `DrawCards` | contents 数组 | `InvestigatorId`，`CardDraw Message` |
| `DrawEncounterCards` | contents 数组 | `Target`，`Int` |
| `DrawEnded` | contents 数组 | `CardDrawId`，`InvestigatorId` |
| `DrawFocusedToHand` | contents 数组 | `InvestigatorId`，`Target`，`Zone`，`CardId` |
| `DrawStartingHand` | contents | `InvestigatorId` |
| `DrawStartingHands` | 仅 tag | — |
| `DrawToHand` | contents 数组 | `InvestigatorId`，`[Card]` |
| `DrawToHandFrom` | contents 数组 | `InvestigatorId`，`DeckSignifier`，`[Card]` |
| `DrewCards` | contents 数组 | `InvestigatorId`，`CardDrew` |
| `DrewPlayerEnemy` | contents 数组 | `InvestigatorId`，`Card` |
| `DrewTreachery` | contents 数组 | `InvestigatorId`，`Maybe DeckSignifier`，`Card` |
| `DrivenInsane` | contents | `InvestigatorId` |
| `EarnAchievement` | contents | `Achievement` |
| `EarnAchievementBy` | contents 数组 | `InvestigatorId`，`Achievement` |
| `EmptyDeck` | contents 数组 | `InvestigatorId`，`Maybe Message` |
| `EndCheckWindow` | 仅 tag | — |
| `EndEnemy` | 仅 tag | — |
| `EndInvestigation` | 仅 tag | — |
| `EndMythos` | 仅 tag | — |
| `EndOfGame` | contents | `Maybe CampaignStep` |
| `EndOfScenario` | contents | `Maybe CampaignStep` |
| `EndPhase` | 仅 tag | — |
| `EndRound` | 仅 tag | — |
| `EndRoundWindow` | 仅 tag | — |
| `EndSearch` | contents 数组 | `InvestigatorId`，`Source`，`Target`，`[(,) Zone ZoneReturnStrategy]` |
| `EndSetup` | 仅 tag | — |
| `EndTurn` | contents | `InvestigatorId` |
| `EndUpkeep` | 仅 tag | — |
| `EnemyAttackMessage` | contents | `EnemyAttackMessage` |
| `EngageMessage` | contents | `EngageMessage` |
| `EnterLocation` | contents 数组 | `InvestigatorId`，`LocationId`，`Maybe Movement` |
| `EvadeMessage` | contents | `EvadeMessage` |
| `ExcessDamage` | contents 数组 | `EnemyId`，`[Message]` |
| `ExcessHealDamage` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `ExhaustMessage` | contents | `ExhaustMessage` |
| `Exile` | contents | `Target` |
| `Exiled` | contents 数组 | `Target`，`Card` |
| `Explore` | contents 数组 | `InvestigatorId`，`Source`，`CardMatcher` |
| `FightMessage` | contents | `FightMessage` |
| `FindAndDrawEncounterCard` | contents 数组 | `InvestigatorId`，`CardMatcher`，`IncludeDiscard` |
| `FindAndDrawEncounterCardWithDeckKey` | contents 数组 | `InvestigatorId`，`CardMatcher`，`IncludeDiscard`，`ScenarioEncounterDeckKey` |
| `FindEncounterCard` | contents 数组 | `InvestigatorId`，`Target`，`[ScenarioZone]`，`CardMatcher`，`FindEncounterCardStrategy` |
| `FinishAction` | 仅 tag | — |
| `FinishedUpgradingDecks` | 仅 tag | — |
| `FinishedWithMulligan` | contents | `InvestigatorId` |
| `Flip` | contents 数组 | `InvestigatorId`，`Source`，`Target` |
| `FlipToEnemyLocation` | contents 数组 | `LocationId`，`Card` |
| `FlipToLocation` | contents 数组 | `LocationId`，`Card` |
| `Flipped` | contents 数组 | `Source`，`Card` |
| `FocusCards` | contents | `[Card]` |
| `FocusChaosTokens` | contents | `[ChaosToken]` |
| `FocusTarotCards` | contents | `[TarotCard]` |
| `ForAction` | contents 数组 | `Action`，`Message` |
| `ForActions` | contents 数组 | `[Action]`，`Message` |
| `ForChoice` | contents 数组 | `Int`，`Message` |
| `ForInvestigator` | contents 数组 | `InvestigatorId`，`Message` |
| `ForInvestigators` | contents 数组 | `[InvestigatorId]`，`Message` |
| `ForPlayer` | contents 数组 | `PlayerId`，`Message` |
| `ForSkillType` | contents 数组 | `SkillType`，`Message` |
| `ForTarget` | contents 数组 | `Target`，`Message` |
| `ForTargets` | contents 数组 | `[Target]`，`Message` |
| `ForTrait` | contents 数组 | `Trait`，`Message` |
| `Force` | contents | `Message` |
| `Forget` | contents | `ScenarioLogKey` |
| `ForgetRecord` | contents | `CampaignLogKey` |
| `ForgetRecordForInvestigator` | contents 数组 | `InvestigatorId`，`CampaignLogKey` |
| `FoundAndDrewEncounterCard` | contents 数组 | `InvestigatorId`，`EncounterCardSource`，`EncounterCard` |
| `FoundEncounterCard` | contents 数组 | `InvestigatorId`，`Target`，`EncounterCard` |
| `FoundEncounterCardFrom` | contents 数组 | `InvestigatorId`，`Target`，`EncounterCardSource`，`EncounterCard` |
| `FoundEnemyInOutOfPlay` | contents 数组 | `OutOfPlayZone`，`InvestigatorId`，`Target`，`EnemyId` |
| `GainActions` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `GainClues` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `GainSurge` | contents 数组 | `Source`，`Target` |
| `GainXP` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `GameOver` | 仅 tag | — |
| `GameOverWith` | contents | `Verdict` |
| `HandleAbilityOption` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `HandleGroupTarget` | contents 数组 | `GroupKey`，`Target`，`[Message]` |
| `HandleGroupTargets` | contents 数组 | `AutoStatus`，`GroupKey`，`Map Target [Message]` |
| `HandleNoRemainingInvestigators` | contents | `Target` |
| `HandleOption` | contents | `CampaignOption` |
| `HandlePointOfFailure` | contents 数组 | `InvestigatorId`，`Target`，`Int` |
| `HandleTargetChoice` | contents 数组 | `InvestigatorId`，`Source`，`Target` |
| `HealAllDamageAndHorror` | contents 数组 | `Target`，`Source` |
| `HealDamageDelayed` | contents 数组 | `Target`，`Source`，`Int` |
| `HealDamageDirectly` | contents 数组 | `Target`，`Source`，`Int` |
| `HealHorrorDelayed` | contents 数组 | `Target`，`Source`，`Int` |
| `HealHorrorDirectly` | contents 数组 | `Target`，`Source`，`Int` |
| `HealHorrorWithAdditional` | contents 数组 | `Target`，`Source`，`Int` |
| `HealTrauma` | contents 数组 | `InvestigatorId`，`Int`，`Int` |
| `HighlightCards` | contents | `[Card]` |
| `HorrorMessage` | contents | `HorrorMessage` |
| `HuntMessage` | contents | `HuntMessage` |
| `If` | contents 数组 | `WindowType`，`[Message]` |
| `IfCardExists` | contents 数组 | `ExtendedCardMatcher`，`[Message]` |
| `IfEnemyExists` | contents 数组 | `EnemyMatcher`，`[Message]` |
| `IgnoreBatch` | contents | `BatchId` |
| `IgnoreGainXP` | contents | `CampaignStep` |
| `InDiscard` | contents 数组 | `InvestigatorId`，`Message` |
| `InHand` | contents 数组 | `InvestigatorId`，`Message` |
| `InSearch` | contents | `Message` |
| `IncreaseCustomization` | contents 数组 | `InvestigatorId`，`CardCode`，`Customization`，`[CustomizationChoice]` |
| `IncreaseFloodLevel` | contents | `LocationId` |
| `IncrementGlobal` | contents 数组 | `Target`，`Key`，`Int` |
| `IncrementRecordCount` | contents 数组 | `CampaignLogKey`，`Int` |
| `IncrementRecordCountForInvestigator` | contents 数组 | `InvestigatorId`，`CampaignLogKey`，`Int` |
| `Incursion` | contents | `LocationId` |
| `InitDeck` | contents | `InitDeckAttrs` |
| `InitiatePlayCard` | contents 数组 | `InvestigatorId`，`Card`，`Maybe Target`（target），`Payment`，`[Window]`（windows），`Bool`（as an action） |
| `InitiatePlayCardAs` | contents 数组 | `InvestigatorId`，`Card`，`Card`，`[Message]`，`ChosenCardStrategy`，`Payment`，`[Window]`，`Bool` |
| `InitiatePlayCardAsChoose` | contents 数组 | `InvestigatorId`，`Card`，`[Card]`，`[Message]`，`ChosenCardStrategy`，`Payment`，`[Window]`，`Bool` |
| `InitiatePlayCardWithWindows` | contents 数组 | `InvestigatorId`，`Card`，`Maybe Target`（target），`Payment`，`[Window]`（windows），`Bool`（as an action） |
| `InsertGlobal` | contents 数组 | `Target`，`Key`，`Value` |
| `Instead` | contents 数组 | `Message`，`Message` |
| `Investigate` | contents | `Investigate` |
| `InvestigatorMessage` | contents | `InvestigatorMessage` |
| `JoinCampaign` | contents | `PlayerId` |
| `KonamiCode` | contents | `PlayerId` |
| `LeaveCampaign` | contents | `InvestigatorId` |
| `LoadDeck` | contents 数组 | `InvestigatorId`，`Deck PlayerCard` |
| `LoadDecklist` | contents 数组 | `PlayerId`，`ArkhamDBDecklist` |
| `LoadScenario` | contents | `ScenarioOptions` |
| `LoadSideDeck` | contents 数组 | `InvestigatorId`，`[PlayerCard]` |
| `LoadTarotDeck` | 仅 tag | — |
| `LocationMoved` | contents | `LocationId` |
| `LookAtRevealed` | contents 数组 | `InvestigatorId`，`Source`，`Target` |
| `LookAtTopOfDeck` | contents 数组 | `InvestigatorId`，`Target`，`Int` |
| `LoseActions` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `LoseAdditionalAction` | contents 数组 | `InvestigatorId`，`AdditionalAction` |
| `LoseControlOfAsset` | contents | `AssetId` |
| `LoseResources` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `LoseTokens` | contents 数组 | `InvestigatorId`，`Source`，`Token`，`TokenLoss` |
| `LoseUnrestrictedActions` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `Move` | contents | `Movement` |
| `MoveAction` | contents 数组 | `InvestigatorId`，`LocationId`（to），`Cost`，`Bool`（as the move action） |
| `MoveAllTo` | contents 数组 | `Source`，`LocationId` |
| `MoveFrom` | contents 数组 | `Source`，`InvestigatorId`，`LocationId` |
| `MoveIgnored` | contents | `InvestigatorId` |
| `MoveTo` | contents | `Movement` |
| `MoveTopOfDeckToBottom` | contents 数组 | `Source`，`DeckSignifier`，`Int` |
| `MoveWithSkillTest` | contents | `Message` |
| `MovedWithSkillTest` | contents 数组 | `SkillTestId`，`Message` |
| `NextAdvanceActStep` | contents 数组 | `ActId`，`Int` |
| `NextAdvanceAgendaStep` | contents 数组 | `AgendaId`，`Int` |
| `NextCampaignStep` | contents | `Maybe CampaignStep` |
| `NextCardPlayed` | contents 数组 | `InvestigatorId`，`Card` |
| `NextScenarioCampaignStep` | contents | `Maybe CampaignStep` |
| `Noop` | 仅 tag | — |
| `ObtainCard` | contents | `CardId` |
| `OpenLogBlock` | contents | `Text` |
| `PaidAbilityCost` | contents 数组 | `InvestigatorId`，`Maybe Action`，`Payment` |
| `PaidAllCosts` | 仅 tag | — |
| `PaidCost` | contents 数组 | `ActiveCostId`，`InvestigatorId`，`Maybe Action`，`Payment` |
| `PaidForCardCost` | contents 数组 | `InvestigatorId`，`Card`，`Payment` |
| `PaidInitialCostForAbility` | contents 数组 | `ActiveCostId`，`InvestigatorId`，`AbilityRef`，`Payment` |
| `PayAdditionalCost` | contents 数组 | `InvestigatorId`，`BatchId`，`Cost` |
| `PayCardCost` | contents 数组 | `InvestigatorId`，`Card`，`[Window]` |
| `PayCommitCosts` | contents 数组 | `InvestigatorId`，`[Card]` |
| `PayCost` | contents 数组 | `ActiveCostId`，`InvestigatorId`，`Bool`，`Cost` |
| `PayCostFinished` | contents | `ActiveCostId` |
| `PayCosts` | contents | `ActiveCostId` |
| `PayForAbility` | contents 数组 | `Ability`，`[Window]` |
| `PayForCardAbility` | contents 数组 | `InvestigatorId`，`Source`，`[Window]`，`Int`，`Payment` |
| `PaySealCost` | contents 数组 | `InvestigatorId`，`CardId`，`Cost` |
| `PerformAction` | contents 数组 | `InvestigatorId`，`Source`，`Action` |
| `PerformReading` | contents | `TarotReading` |
| `PerformTarotReading` | 仅 tag | — |
| `PerformedActions` | contents 数组 | `InvestigatorId`，`[Action]` |
| `PhaseStep` | contents 数组 | `PhaseStep`，`[Message]` |
| `PickSupply` | contents 数组 | `InvestigatorId`，`Supply` |
| `PlaceAsset` | contents 数组 | `AssetId`，`Placement` |
| `PlaceBreaches` | contents 数组 | `Target`，`Int` |
| `PlaceConcealedCard` | contents 数组 | `InvestigatorId`，`ConcealedCardId`，`Placement` |
| `PlaceConcealedCards` | contents 数组 | `InvestigatorId`，`[ConcealedCardId]`，`[LocationId]` |
| `PlaceCosmos` | contents 数组 | `InvestigatorId`，`LocationId`，`CosmosLocation Card LocationId` |
| `PlaceDoomOnAgenda` | contents 数组 | `Source`，`Int`，`CanAdvance` |
| `PlaceEnemy` | contents 数组 | `EnemyId`，`Placement` |
| `PlaceEnemyLocation` | contents 数组 | `LocationId`，`Card` |
| `PlaceEnemyOutOfPlay` | contents 数组 | `OutOfPlayZone`，`EnemyId` |
| `PlaceEvent` | contents 数组 | `EventId`，`Placement` |
| `PlaceGrid` | contents | `GridLocation` |
| `PlaceInBonded` | contents 数组 | `InvestigatorId`，`Card` |
| `PlaceInvestigator` | contents 数组 | `InvestigatorId`，`Placement` |
| `PlaceKey` | contents 数组 | `Target`，`ArkhamKey` |
| `PlaceLocation` | contents 数组 | `LocationId`，`Card` |
| `PlaceLocationMatching` | contents | `CardMatcher` |
| `PlaceLocationWith` | contents 数组 | `LocationId`，`Card`，`Update Location` |
| `PlaceNextTo` | contents 数组 | `Target`，`[Card]` |
| `PlaceReferenceCard` | contents 数组 | `Target`，`CardCode` |
| `PlaceScarletKey` | contents 数组 | `ScarletKeyId`，`Placement` |
| `PlaceSeal` | contents 数组 | `Target`，`Seal` |
| `PlaceSkill` | contents 数组 | `SkillId`，`Placement` |
| `PlaceSwarmCards` | contents 数组 | `InvestigatorId`，`EnemyId`，`Int` |
| `PlaceTarot` | contents 数组 | `InvestigatorId`，`TarotCard` |
| `PlaceTreachery` | contents 数组 | `TreacheryId`，`Placement` |
| `PlaceUnderneath` | contents 数组 | `Target`，`[Card]` |
| `PlacedLocation` | contents 数组 | `Name`，`CardCode`，`LocationId` |
| `PlacedLocationDirection` | contents 数组 | `LocationId`，`Direction`，`LocationId` |
| `PlacedSwarmCard` | contents 数组 | `EnemyId`，`Card` |
| `PlacedUnderneath` | contents 数组 | `Target`，`Card` |
| `PlayCard` | contents 数组 | `InvestigatorId`，`Card`，`Maybe Target`（target），`Payment`，`[Window]`（windows），`Bool`（as an action） |
| `PlayerWindow` | contents 数组 | `InvestigatorId`，`[UI Message]`，`Bool`，`Bool` |
| `PreScenarioSetup` | 仅 tag | — |
| `PredatorsAttack` | 仅 tag | — |
| `Priority` | contents | `Message` |
| `PutAllFocusedIntoDiscard` | contents 数组 | `InvestigatorId`，`Target` |
| `PutCampaignCardIntoPlay` | contents 数组 | `InvestigatorId`，`CardDef` |
| `PutCardIntoPlay` | contents 数组 | `InvestigatorId`，`Card`，`Maybe Target`，`Payment`，`[Window]` |
| `PutCardIntoPlayById` | contents 数组 | `InvestigatorId`，`CardId`，`Maybe Target`，`Payment`，`[Window]` |
| `PutCardIntoPlayWithAdditionalCosts` | contents 数组 | `InvestigatorId`，`Card`，`Maybe Target`，`Payment`，`[Window]` |
| `PutCardOnBottomOfDeck` | contents 数组 | `InvestigatorId`，`DeckSignifier`，`Card` |
| `PutCardOnTopOfDeck` | contents 数组 | `InvestigatorId`，`DeckSignifier`，`Card` |
| `PutLocationInCenter` | contents | `LocationId` |
| `PutLocationInFrontOf` | contents 数组 | `InvestigatorId`，`LocationId` |
| `PutOnBottomOfDeck` | contents 数组 | `InvestigatorId`，`DeckSignifier`，`Target` |
| `PutOnTopOfDeck` | contents 数组 | `InvestigatorId`，`DeckSignifier`，`Target` |
| `QuietlyRemoveFromGame` | contents | `Target` |
| `RaiseShared` | contents 数组 | `SharedKey`，`Int` |
| `ReassignDamage` | contents 数组 | `Source`，`Target`，`Int` |
| `ReassignHorror` | contents 数组 | `Source`，`Target`，`Int` |
| `Record` | contents | `CampaignLogKey` |
| `RecordCount` | contents 数组 | `CampaignLogKey`，`Int` |
| `RecordForInvestigator` | contents 数组 | `InvestigatorId`，`CampaignLogKey` |
| `RecordScreamedAlly` | contents | `CardCode` |
| `RecordSetInsert` | contents 数组 | `CampaignLogKey`，`[SomeRecorded]` |
| `RecordSetReplace` | contents 数组 | `CampaignLogKey`，`SomeRecorded`，`SomeRecorded` |
| `RefillSlots` | contents 数组 | `InvestigatorId`，`[AssetId]` |
| `ReloadDecks` | 仅 tag | — |
| `Remember` | contents | `ScenarioLogKey` |
| `Remove` | contents | `Target` |
| `RemoveAllAttachments` | contents 数组 | `Source`，`Target` |
| `RemoveAllConcealed` | 仅 tag | — |
| `RemoveAllCopiesOfCardFromGame` | contents 数组 | `InvestigatorId`，`CardCode` |
| `RemoveAllCopiesOfEncounterCardFromGame` | contents | `CardMatcher` |
| `RemoveBreaches` | contents 数组 | `Target`，`Int` |
| `RemoveCampaignCardFromDeck` | contents 数组 | `InvestigatorId`，`CardDef` |
| `RemoveCampaignModifiersForAll` | contents | `[ModifierType]` |
| `RemoveCard` | contents | `CardId` |
| `RemoveCardEntity` | contents 数组 | `UUID`，`Card` |
| `RemoveCardFromDeckForCampaign` | contents 数组 | `InvestigatorId`，`CardId` |
| `RemoveCardFromHand` | contents 数组 | `InvestigatorId`，`CardId` |
| `RemoveCardFromScenarioDeck` | contents 数组 | `ScenarioDeckKey`，`Card` |
| `RemoveCardFromSearch` | contents 数组 | `InvestigatorId`，`CardId` |
| `RemoveCompletedActFromGame` | contents 数组 | `Int`，`ActId` |
| `RemoveCustomChaosBag` | contents | `Text` |
| `RemoveDiscardFromGame` | contents | `InvestigatorId` |
| `RemoveEnemyLocation` | contents | `LocationId` |
| `RemoveFromBearersDeckOrDiscard` | contents | `PlayerCard` |
| `RemoveFromDiscard` | contents 数组 | `InvestigatorId`，`CardId` |
| `RemoveFromEncounterDeck` | contents | `EncounterCard` |
| `RemoveFromEncounterDiscard` | contents | `EncounterCard` |
| `RemoveFromGame` | contents | `Target` |
| `RemoveFromPlay` | contents | `Source` |
| `RemoveFromUnderneath` | contents 数组 | `Target`，`[Card]` |
| `RemoveInvestigatorFromCampaign` | contents | `InvestigatorId` |
| `RemoveOption` | contents | `CampaignOption` |
| `RemovePlayerCardFromGame` | contents 数组 | `Bool`（remember it was removed），`Card` |
| `RemoveRecordSetEntries` | contents 数组 | `CampaignLogKey`，`[SomeRecorded]` |
| `RemoveScarletKey` | contents | `ScarletKeyId` |
| `RemoveSlot` | contents 数组 | `InvestigatorId`，`SlotType` |
| `RemoveSlotFrom` | contents 数组 | `InvestigatorId`，`Source`，`SlotType` |
| `RemovedFromGame` | contents | `Card` |
| `RemovedFromPlay` | contents | `Source` |
| `RemovedLocation` | contents | `LocationId` |
| `ReplaceAct` | contents 数组 | `ActId`，`Card` |
| `ReplaceAgenda` | contents 数组 | `AgendaId`，`Card` |
| `ReplaceAsset` | contents 数组 | `AssetId`，`CardDef` |
| `ReplaceCard` | contents 数组 | `CardId`，`Card` |
| `ReplaceCurrentCardDraw` | contents 数组 | `InvestigatorId`，`CardDraw Message` |
| `ReplaceEnemy` | contents 数组 | `EnemyId`，`Card`，`ReplaceStrategy` |
| `ReplaceInvestigator` | contents 数组 | `InvestigatorId`，`ArkhamDBDecklist` |
| `ReplaceInvestigatorAsset` | contents 数组 | `InvestigatorId`，`AssetId`，`Card` |
| `ReplaceLocation` | contents 数组 | `LocationId`，`Card`，`ReplaceStrategy` |
| `ReplacedInvestigatorAsset` | contents 数组 | `InvestigatorId`，`AssetId` |
| `ReportXp` | contents | `XpBreakdown` |
| `RequestAnotherChaosToken` | contents 数组 | `InvestigatorId`，`Source` |
| `RequestedEncounterCard` | contents 数组 | `Source`，`Maybe InvestigatorId`，`Maybe EncounterCard` |
| `RequestedEncounterCards` | contents 数组 | `Target`，`[EncounterCard]` |
| `RequestedPlayerCard` | contents 数组 | `InvestigatorId`，`Source`，`Maybe PlayerCard`，`[PlayerCard]` |
| `RequestedSetAsideCard` | contents 数组 | `Source`，`Card` |
| `RescuedCard` | contents 数组 | `InvestigatorId`，`Card` |
| `Reset` | contents | `Target` |
| `ResetActDeckToStage` | contents | `Int` |
| `ResetAgendaDeckToStage` | contents | `Int` |
| `ResetGame` | 仅 tag | — |
| `ResetInvestigators` | 仅 tag | — |
| `ResetLocationOffsets` | 仅 tag | — |
| `ResetMetadata` | contents | `Target` |
| `ResolveAmounts` | contents 数组 | `InvestigatorId`，`[(,) NamedUUID Int]`，`Target` |
| `ResolveDestiny` | contents | `TarotCard` |
| `ResolveEvent` | contents 数组 | `InvestigatorId`，`EventId`，`Maybe Target`，`[Window]` |
| `ResolveEventChoice` | contents 数组 | `InvestigatorId`，`EventId`，`Int`，`Maybe Target`，`[Window]` |
| `ResolveMovement` | contents | `InvestigatorId` |
| `ResolveRevelation` | contents 数组 | `InvestigatorId`，`Card` |
| `ResolveSkill` | contents | `SkillId` |
| `ResolveTreachery` | contents 数组 | `InvestigatorId`，`TreacheryId` |
| `ResolveWindowInitiations` | contents 数组 | `InvestigatorId`，`[Window]`，`[(,,) Ability [Window] [Message]]` |
| `ResolvedAbility` | contents | `Ability` |
| `ResolvedCard` | contents 数组 | `InvestigatorId`，`Card` |
| `ResolvedMovement` | contents 数组 | `InvestigatorId`，`MovementId` |
| `ResolvedPlayCard` | contents 数组 | `InvestigatorId`，`Card` |
| `RestartScenario` | 仅 tag | — |
| `Retain` | contents | `Message` |
| `RetireInvestigator` | contents | `InvestigatorId` |
| `ReturnLocationToGame` | contents | `LocationId` |
| `ReturnToHand` | contents 数组 | `InvestigatorId`，`Target` |
| `RevealCard` | contents | `CardId` |
| `RevealLocation` | contents 数组 | `Maybe InvestigatorId`，`LocationId` |
| `RevealUntilFirst` | contents 数组 | `InvestigatorId`，`Source`，`DeckSignifier`，`ExtendedCardMatcher` |
| `RevealedCards` | contents 数组 | `InvestigatorId`，`Source`，`DeckSignifier`，`Maybe Card`，`[Card]` |
| `Revelation` | contents 数组 | `InvestigatorId`，`Source` |
| `RevelationChoice` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `RevelationSkipped` | contents 数组 | `InvestigatorId`，`Source` |
| `RevertAct` | contents | `ActId` |
| `RevertAgenda` | contents | `AgendaId` |
| `RotateTarot` | contents | `TarotCard` |
| `Run` | contents | `[Message]` |
| `RunCardSteps` | contents 数组 | `CardCode`，`Value`，`[Value]` |
| `RunCosmos` | contents 数组 | `InvestigatorId`，`LocationId`，`[Message]` |
| `RunCustomSteps` | contents 数组 | `Target`，`Value`，`Value` |
| `RunDestiny` | 仅 tag | — |
| `ScenarioCampaignStep` | contents | `CampaignStep` |
| `ScenarioCountDecrementBy` | contents 数组 | `ScenarioCountKey`，`Int` |
| `ScenarioCountIncrementBy` | contents 数组 | `ScenarioCountKey`，`Int` |
| `ScenarioCountSet` | contents 数组 | `ScenarioCountKey`，`Int` |
| `ScenarioResolution` | contents | `Resolution` |
| `ScenarioResolutionStep` | contents 数组 | `Int`，`Resolution` |
| `ScenarioSpecific` | contents 数组 | `Text`，`Value` |
| `SealMessage` | contents | `SealMessage` |
| `SearchMessage` | contents | `SearchMessage` |
| `SeatResolved` | contents 数组 | `BatchId`，`PlayerId` |
| `SendMessage` | contents 数组 | `Target`，`Message` |
| `SetActDeck` | 仅 tag | — |
| `SetActDeckCards` | contents 数组 | `Int`，`[Card]` |
| `SetActions` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `SetActiveCard` | contents | `Card` |
| `SetActiveCostChosenAction` | contents 数组 | `ActiveCostId`，`Action` |
| `SetActiveInvestigator` | contents | `InvestigatorId` |
| `SetActivePlayer` | contents | `PlayerId` |
| `SetAgendaDeck` | 仅 tag | — |
| `SetAgendaDeckCards` | contents 数组 | `Int`，`[Card]` |
| `SetAsIfAtIgnored` | contents 数组 | `InvestigatorId`，`Bool`（ignored） |
| `SetAsIfRuling` | contents | `AsIfRuling` |
| `SetAsideCards` | contents | `[Card]` |
| `SetBearer` | contents 数组 | `Target`，`InvestigatorId` |
| `SetCampaignLog` | contents | `CampaignLog` |
| `SetCampaignMeta` | contents | `Value` |
| `SetCampaignStep` | contents | `CampaignStep` |
| `SetCardAside` | contents | `Card` |
| `SetCardOption` | contents 数组 | `InvestigatorId`，`CardCode`，`Text`，`OptionValue` |
| `SetCardOwner` | contents 数组 | `CardId`，`InvestigatorId` |
| `SetCardSilenced` | contents 数组 | `InvestigatorId`，`CardCode`，`Bool`（silenced） |
| `SetConnections` | contents 数组 | `LocationId`，`[LocationMatcher]` |
| `SetCost` | contents 数组 | `ActiveCostId`，`Cost` |
| `SetCurrentActDeck` | contents 数组 | `Int`，`[Card]` |
| `SetCurrentAgendaDeck` | contents 数组 | `Int`，`[Card]` |
| `SetCustomChaosBag` | contents 数组 | `Text`，`CustomChaosBag` |
| `SetCustomRandomWeaknessPool` | contents 数组 | `Bool`，`[Text]` |
| `SetDecksLayout` | contents | `[GridTemplateRow]` |
| `SetDestiny` | contents | `Map Scope TarotCard` |
| `SetDriver` | contents 数组 | `AssetId`，`InvestigatorId` |
| `SetEncounterDeck` | contents | `Deck EncounterCard` |
| `SetFlippable` | contents 数组 | `LocationId`，`Bool`（flippable） |
| `SetFloodLevel` | contents 数组 | `LocationId`，`FloodLevel` |
| `SetGameRunWindows` | contents | `Bool`（enabled） |
| `SetGameState` | contents | `GameState` |
| `SetGlobal` | contents 数组 | `Target`，`Key`，`Value` |
| `SetInvestigator` | contents 数组 | `PlayerId`，`Investigator` |
| `SetInvestigatorForm` | contents 数组 | `InvestigatorId`，`InvestigatorForm` |
| `SetLayout` | contents | `[GridTemplateRow]` |
| `SetLocationGroup` | contents 数组 | `LocationId`，`GroupMembership` |
| `SetLocationLabel` | contents 数组 | `LocationId`，`Text` |
| `SetLocationOffset` | contents 数组 | `LocationId`，`Double`，`Double` |
| `SetLocationOutOfGame` | contents | `LocationId` |
| `SetMovement` | contents 数组 | `InvestigatorId`，`Movement` |
| `SetNoRemainingInvestigatorsHandler` | contents | `Target` |
| `SetOriginalCardCode` | contents | `CardCode` |
| `SetPartnerStatus` | contents 数组 | `CardCode`，`PartnerStatus` |
| `SetPerformTarotReadings` | contents | `Bool`（enabled） |
| `SetPhase` | contents | `Phase` |
| `SetPlayerCustomRandomWeaknessPool` | contents 数组 | `PlayerId`，`Bool`，`[Text]` |
| `SetPlayerOrder` | 仅 tag | — |
| `SetScenarioDeck` | contents 数组 | `ScenarioDeckKey`，`[Card]` |
| `SetScenarioDifficulty` | contents | `Difficulty` |
| `SetScenarioMeta` | contents | `Value` |
| `SetTrauma` | contents 数组 | `InvestigatorId`，`Int`，`Int` |
| `SetUltimatumsAndBoonsEnabled` | contents | `Bool`（enabled） |
| `SetXP` | contents 数组 | `InvestigatorId`，`Int` |
| `Setup` | 仅 tag | — |
| `SetupInvestigator` | contents | `InvestigatorId` |
| `SetupInvestigators` | 仅 tag | — |
| `SetupStep` | contents 数组 | `Target`，`Int` |
| `ShuffleAllFocusedIntoDeck` | contents 数组 | `InvestigatorId`，`Target` |
| `ShuffleAllInEncounterDiscardBackIn` | contents | `CardCode` |
| `ShuffleBackIntoEncounterDeck` | contents 数组 | `Source`，`Target` |
| `ShuffleCardsIntoBottomOfDeck` | contents 数组 | `DeckSignifier`，`Int`，`[Card]` |
| `ShuffleCardsIntoDeck` | contents 数组 | `DeckSignifier`，`[Card]` |
| `ShuffleCardsIntoTopOfDeck` | contents 数组 | `DeckSignifier`，`Int`，`[Card]` |
| `ShuffleDeck` | contents | `DeckSignifier` |
| `ShuffleDiscardBackIn` | contents | `InvestigatorId` |
| `ShuffleEncounterDiscardBackIn` | 仅 tag | — |
| `ShuffleEncounterDiscardBackInByKey` | contents | `ScenarioEncounterDeckKey` |
| `ShuffleIntoDeck` | contents 数组 | `DeckSignifier`，`Target` |
| `ShuffleScenarioDeckIntoEncounterDeck` | contents | `ScenarioDeckKey` |
| `Simultaneously` | contents | `[Message]` |
| `SkillTestMessage` | contents | `SkillTestMessage` |
| `SkippedWindow` | contents | `InvestigatorId` |
| `SlotSourceRemovedFromPlay` | contents | `Source` |
| `SpawnEnemyAt` | contents 数组 | `Card`，`LocationId` |
| `SpawnEnemyAtEngagedWith` | contents 数组 | `Card`，`LocationId`，`InvestigatorId` |
| `SpawnMessage` | contents | `SpawnMessage` |
| `SpendActions` | contents 数组 | `InvestigatorId`，`Source`，`[Action]`，`Int` |
| `SpendClues` | contents 数组 | `Int`，`[InvestigatorId]` |
| `SpendResources` | contents 数组 | `InvestigatorId`，`Int` |
| `SpendShared` | contents 数组 | `SharedKey`，`Int` |
| `SpendUses` | contents 数组 | `Source`，`Target`，`UseType`，`Int` |
| `SpendXP` | contents 数组 | `InvestigatorId`，`Int` |
| `SpentAllUses` | contents | `Target` |
| `StandaloneSetup` | 仅 tag | — |
| `StartCampaign` | 仅 tag | — |
| `StartScenario` | contents 数组 | `ScenarioId`，`Maybe ScenarioOptions` |
| `StoryMessage` | contents | `StoryMessage` |
| `SufferTrauma` | contents 数组 | `InvestigatorId`，`Int`，`Int` |
| `Surge` | contents 数组 | `InvestigatorId`，`Source` |
| `SwapPlaces` | contents 数组 | `(,) Target LocationId`，`(,) Target LocationId` |
| `TakeActions` | contents 数组 | `InvestigatorId`，`[Action]`，`Cost` |
| `TakeControlOfAsset` | contents 数组 | `InvestigatorId`，`AssetId` |
| `TakeControlOfSetAsideAsset` | contents 数组 | `InvestigatorId`，`Card` |
| `TakeResources` | contents 数组 | `InvestigatorId`，`Int`（how many），`Source`，`Bool`（as the resource action） |
| `TakeStartingResources` | contents | `InvestigatorId` |
| `TakenActions` | contents 数组 | `InvestigatorId`，`[Action]` |
| `TokenMessage` | contents | `TokenMessage` |
| `UndoAction` | 仅 tag | — |
| `UnfocusCards` | 仅 tag | — |
| `UnfocusChaosTokens` | 仅 tag | — |
| `UnfocusTarotCards` | 仅 tag | — |
| `UnretireInvestigator` | contents | `InvestigatorId` |
| `UnrevealLocation` | contents | `LocationId` |
| `UnsetActiveCard` | 仅 tag | — |
| `UpdateCardSetting` | contents 数组 | `InvestigatorId`，`CardCode`，`SetCardSetting` |
| `UpdateEffectMeta` | contents 数组 | `EffectId`，`EffectMetadata Message` |
| `UpdateEnemy` | contents 数组 | `EnemyId`，`Update Enemy` |
| `UpdateEventMeta` | contents 数组 | `EventId`，`Value` |
| `UpdateEventTarget` | contents 数组 | `EventId`，`Maybe Target` |
| `UpdateGlobalSetting` | contents 数组 | `InvestigatorId`，`SetGlobalSetting` |
| `UpdateHistory` | contents 数组 | `InvestigatorId`，`HistoryItem` |
| `UpdateLocation` | contents 数组 | `LocationId`，`Update Location` |
| `UpgradeDeck` | contents 数组 | `InvestigatorId`，`Maybe Text`，`Deck PlayerCard` |
| `UpgradeDecklist` | contents 数组 | `InvestigatorId`，`ArkhamDBDecklist` |
| `UpgradingDecks` | 仅 tag | — |
| `UseAbility` | contents 数组 | `InvestigatorId`，`Ability`，`[Window]` |
| `UseCardAbility` | contents 数组 | `InvestigatorId`，`Source`，`Int`，`[Window]`，`Payment` |
| `UseCardAbilityChoice` | contents 数组 | `InvestigatorId`，`Source`，`Int`，`AbilityMetadata`，`[Window]`，`Payment` |
| `UseCardAbilityChoiceTarget` | contents 数组 | `InvestigatorId`，`Source`，`Int`，`Target`，`[Window]`，`Payment` |
| `UseCardAbilityStep` | contents 数组 | `InvestigatorId`，`Source`，`Int`，`[Window]`，`Payment`，`Int` |
| `UseEffectAction` | contents 数组 | `InvestigatorId`，`EffectId`，`[Window]` |
| `UseSupply` | contents 数组 | `InvestigatorId`，`Supply` |
| `When` | contents | `Message` |
| `WhenCanMove` | contents 数组 | `InvestigatorId`，`[Message]` |
| `WhenWillEnterLocation` | contents 数组 | `InvestigatorId`，`LocationId` |
| `Will` | contents | `Message` |
| `WindowAsk` | contents 数组 | `[Window]`，`PlayerId`，`Question Message` |
| `Would` | contents 数组 | `BatchId`，`[Message]` |

## ModifierType

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `AbilityModifier` | contents 数组 | `Target`，`Int`，`ModifierType` |
| `ActIsAgenda` | 仅 tag | — |
| `ActionCostModifier` | contents | `Int` |
| `ActionCostOf` | contents 数组 | `ActionTarget`，`Int` |
| `ActionCostSetToModifier` | contents | `Int` |
| `ActionDoesNotCauseAttacksOfOpportunity` | contents | `Action` |
| `ActionDoesNotCountAsRepeatedAction` | 仅 tag | — |
| `ActionSkillModifier` | 同级字段 | `action :: Action`，`skillType :: SkillType`，`value :: Int` |
| `ActionsAreFree` | 仅 tag | — |
| `AddChaosTokenValue` | contents | `ChaosTokenValue` |
| `AddKeyword` | contents | `Keyword` |
| `AddSkillIcons` | contents | `[SkillIcon]` |
| `AddSkillToOtherSkill` | contents 数组 | `SkillType`，`SkillType` |
| `AddSkillValue` | contents | `SkillType` |
| `AddSkillValueOf` | contents 数组 | `SkillType`，`InvestigatorId` |
| `AddTrait` | contents | `Trait` |
| `AdditionalActionCostOf` | contents 数组 | `ActionTarget`，`Int` |
| `AdditionalActions` | contents 数组 | `Text`，`Source`，`Int` |
| `AdditionalCost` | contents | `Cost` |
| `AdditionalCostToCommit` | contents 数组 | `InvestigatorId`，`Cost` |
| `AdditionalCostToEnter` | contents | `Cost` |
| `AdditionalCostToEnterMatching` | contents 数组 | `LocationMatcher`，`Cost` |
| `AdditionalCostToExplore` | contents | `Cost` |
| `AdditionalCostToInvestigate` | contents | `Cost` |
| `AdditionalCostToLeave` | contents | `Cost` |
| `AdditionalCostToMove` | contents | `Cost` |
| `AdditionalCostToPerformAction` | contents 数组 | `ActionTarget`，`Cost` |
| `AdditionalCostToResign` | contents | `Cost` |
| `AdditionalPlayCostOf` | contents 数组 | `ExtendedCardMatcher`，`Cost` |
| `AdditionalResources` | contents | `Int` |
| `AdditionalRevelations` | contents | `Int` |
| `AdditionalSlot` | contents | `SlotType` |
| `AdditionalStartingCards` | contents | `[Card]` |
| `AdditionalStartingUses` | contents | `Int` |
| `AdditionalTargets` | contents | `Int` |
| `AlternateEvadeField` | contents | `SomeField Enemy` |
| `AlternateFightField` | contents | `SomeField Enemy` |
| `AlternateResourceCost` | contents 数组 | `CardMatcher`，`Cost` |
| `AlternateSuccess` | contents | `Target` |
| `AlternateSuccessfullInvestigation` | contents | `Target` |
| `AlternateUpkeepDraw` | contents | `Target` |
| `AlternativeReady` | contents | `Source` |
| `AnySkillValue` | contents | `Int` |
| `AnySkillValueCalculated` | contents | `GameCalculation` |
| `AsIfAloneForPlayerCards` | 仅 tag | — |
| `AsIfAlsoAt` | contents | `LocationId` |
| `AsIfAt` | contents | `LocationId` |
| `AsIfEnemyFight` | contents | `Int` |
| `AsIfEngagedWith` | contents | `EnemyId` |
| `AsIfInHand` | contents | `Card` |
| `AsIfInHandFor` | contents 数组 | `ForPlay`，`CardId` |
| `AsIfInHandForEffects` | contents | `CardId` |
| `AsIfNotEngagedWith` | contents | `EnemyId` |
| `AsIfResourcePool` | contents | `AssetId` |
| `AsIfTurn` | contents | `InvestigatorId` |
| `AsIfUnderControlOf` | contents | `InvestigatorId` |
| `AttackDealsEitherDamageOrHorror` | 仅 tag | — |
| `AttackRangeIncrease` | contents | `Int` |
| `AttacksCannotBeCancelled` | 仅 tag | — |
| `AutomaticallyFailIfSucceedByAtLeast` | contents | `Int` |
| `Barricades` | contents | `[LocationId]` |
| `BaseShroud` | contents | `Int` |
| `BaseSkill` | contents | `Int` |
| `BaseSkillOf` | 同级字段 | `skillType :: SkillType`，`value :: Int` |
| `BaseSkillOfCalculated` | 同级字段 | `skillType :: SkillType`，`calculation :: GameCalculation` |
| `BaseStartingResources` | contents | `Int` |
| `BecomeHomunculusWhenDefeated` | 仅 tag | — |
| `BecomeInvestigator` | contents | `InvestigatorId` |
| `BecomesFast` | contents | `WindowMatcher` |
| `Blank` | 仅 tag | — |
| `BlankExceptForcedAbilities` | 仅 tag | — |
| `Blocked` | 仅 tag | — |
| `BondedInsteadOfDiscard` | 仅 tag | — |
| `BondedInsteadOfShuffle` | 仅 tag | — |
| `BountiesOnly` | 仅 tag | — |
| `CalculatedDifficulty` | contents | `GameCalculation` |
| `CalculatedSkillModifier` | 同级字段 | `skillType :: SkillType`，`calculation :: GameCalculation` |
| `CampaignModifier` | contents | `Text` |
| `CanAssignDamageToAsset` | contents | `AssetId` |
| `CanAssignDamageToInvestigator` | contents | `InvestigatorId` |
| `CanAssignHorrorToAsset` | contents | `AssetId` |
| `CanAssignHorrorToInvestigator` | contents | `InvestigatorId` |
| `CanBeAssignedDirectDamage` | 仅 tag | — |
| `CanBeAttackedAsIfEnemy` | 仅 tag | — |
| `CanBeFoughtAsIfAtYourLocation` | 仅 tag | — |
| `CanBecomeFast` | contents | `CardMatcher` |
| `CanCommitToSkillTestPerformedByAnInvestigatorAt` | contents | `LocationMatcher` |
| `CanCommitToSkillTestsAsIfInHand` | contents | `Card` |
| `CanEnterEmptySpace` | 仅 tag | — |
| `CanEvadeOverride` | contents | `CriteriaOverride` |
| `CanHealAtFull` | contents 数组 | `SourceMatcher`，`DamageType` |
| `CanIgnoreAspect` | contents | `AspectMatcher` |
| `CanIgnoreBarriers` | 仅 tag | — |
| `CanIgnoreLimit` | 仅 tag | — |
| `CanModify` | contents | `ModifierType` |
| `CanMoveWith` | contents | `InvestigatorMatcher` |
| `CanOnlyBeAttackedByAbilityOn` | contents | `Set CardCode` |
| `CanOnlyBeDefeatedBy` | contents | `SourceMatcher` |
| `CanOnlyBeDefeatedByDamage` | 仅 tag | — |
| `CanOnlyUseCardsInRole` | contents | `ClassSymbol` |
| `CanPlayAtLocation` | contents 数组 | `CardMatcher`，`LocationMatcher` |
| `CanPlayFromDiscard` | contents | `CardMatcher` |
| `CanPlayTopOfDeck` | contents | `CardMatcher` |
| `CanPlayTopmostOfDiscard` | contents | `(,) Maybe CardType [Trait]` |
| `CanPlayUnderControlOf` | contents 数组 | `CardMatcher`，`InvestigatorMatcher` |
| `CanPlayWithOverride` | contents | `CriteriaOverride` |
| `CanReduceCostOf` | contents 数组 | `CardMatcher`，`Int` |
| `CanResolveToken` | contents 数组 | `ChaosTokenFace`，`Target` |
| `CanRetaliateWhileExhausted` | 仅 tag | — |
| `CanSpendResourcesOnCardFromInvestigator` | contents 数组 | `InvestigatorMatcher`，`CardMatcher` |
| `CanSpendUsesAsResourceOnCardFromInvestigator` | contents 数组 | `AssetId`，`UseType`，`InvestigatorMatcher`，`CardMatcher` |
| `CanTakeEncounterTestForOthers` | 仅 tag | — |
| `CancelAnyChaosToken` | contents | `ChaosTokenMatcher` |
| `CancelAnyChaosTokenAndDrawAnother` | contents | `ChaosTokenMatcher` |
| `CancelAttacksByEnemies` | contents 数组 | `Card`，`EnemyMatcher` |
| `CancelEachCommittedCard` | 仅 tag | — |
| `CancelEffects` | 仅 tag | — |
| `CancelMovement` | contents | `MovementId` |
| `CancelOneDamageOrHorror` | 仅 tag | — |
| `CancelSkills` | 仅 tag | — |
| `Cancelled` | 仅 tag | — |
| `CannotAffectOtherPlayersWithPlayerEffectsExceptDamage` | 仅 tag | — |
| `CannotAssignDamage` | contents | `InvestigatorId` |
| `CannotAttack` | 仅 tag | — |
| `CannotAttackDuringEnemyPhase` | 仅 tag | — |
| `CannotAttackEnemy` | contents | `EnemyId` |
| `CannotBeAdvancedByDoomThreshold` | 仅 tag | — |
| `CannotBeAttacked` | 仅 tag | — |
| `CannotBeAttackedBy` | contents | `EnemyMatcher` |
| `CannotBeAttackedByPlayerSourcesExcept` | contents | `SourceMatcher` |
| `CannotBeDamaged` | 仅 tag | — |
| `CannotBeDamagedByPlayerSources` | contents | `SourceMatcher` |
| `CannotBeDamagedByPlayerSourcesExcept` | contents | `SourceMatcher` |
| `CannotBeDamagedBySourcesExcept` | contents | `SourceMatcher` |
| `CannotBeDefeated` | 仅 tag | — |
| `CannotBeDefeatedBy` | contents | `SourceMatcher` |
| `CannotBeDisengagedBy` | contents | `SourceMatcher` |
| `CannotBeEngaged` | 仅 tag | — |
| `CannotBeEngagedBy` | contents | `EnemyMatcher` |
| `CannotBeEngagedByPlayerSourcesExcept` | contents | `SourceMatcher` |
| `CannotBeEnteredBy` | contents | `EnemyMatcher` |
| `CannotBeEvaded` | 仅 tag | — |
| `CannotBeEvadedByPlayerSourcesExcept` | contents | `SourceMatcher` |
| `CannotBeExhaustedBy` | contents | `SourceMatcher` |
| `CannotBeFlipped` | 仅 tag | — |
| `CannotBeFlooded` | 仅 tag | — |
| `CannotBeFullyFlooded` | 仅 tag | — |
| `CannotBeHuntedBy` | contents | `EnemyMatcher` |
| `CannotBeMoved` | 仅 tag | — |
| `CannotBeMovedBy` | contents | `SourceMatcher` |
| `CannotBeRemovedBy` | contents | `SourceMatcher` |
| `CannotBeRevealed` | 仅 tag | — |
| `CannotCancelCardOrGameEffects` | 仅 tag | — |
| `CannotCancelHorror` | 仅 tag | — |
| `CannotCancelHorrorFrom` | contents | `Source` |
| `CannotCancelOrIgnoreChaosToken` | contents | `ChaosTokenFace` |
| `CannotCommitCards` | contents | `CardMatcher` |
| `CannotCommitToOtherInvestigatorsSkillTests` | 仅 tag | — |
| `CannotDealDamage` | 仅 tag | — |
| `CannotDiscoverClues` | 仅 tag | — |
| `CannotDiscoverCluesAt` | contents | `LocationMatcher` |
| `CannotDiscoverCluesExceptAsResultOfInvestigation` | contents | `LocationMatcher` |
| `CannotDisengageEnemies` | 仅 tag | — |
| `CannotDrawCards` | 仅 tag | — |
| `CannotDrawCardsFromPlayerCardEffects` | 仅 tag | — |
| `CannotDrawEncounterCards` | 仅 tag | — |
| `CannotEndTurn` | 仅 tag | — |
| `CannotEngage` | contents | `InvestigatorId` |
| `CannotEnter` | contents | `LocationId` |
| `CannotEnterExcept` | contents 数组 | `LocationId`，`SourceMatcher` |
| `CannotEnterPlay` | contents | `CardMatcher` |
| `CannotEnterVehicle` | contents | `AssetMatcher` |
| `CannotEvade` | contents | `EnemyMatcher` |
| `CannotExplore` | 仅 tag | — |
| `CannotFight` | contents | `EnemyMatcher` |
| `CannotGainAdditionalActions` | 仅 tag | — |
| `CannotGainResources` | 仅 tag | — |
| `CannotGainResourcesFromPlayerCardEffects` | 仅 tag | — |
| `CannotGainXP` | 仅 tag | — |
| `CannotHaveAttachments` | 仅 tag | — |
| `CannotHaveDamageHealed` | 仅 tag | — |
| `CannotHaveHorrorHealed` | 仅 tag | — |
| `CannotHealDamage` | 仅 tag | — |
| `CannotHealHorror` | 仅 tag | — |
| `CannotHealHorrorOnOtherCards` | contents | `Target` |
| `CannotIgnoreCardOrGameEffects` | 仅 tag | — |
| `CannotInvestigate` | 仅 tag | — |
| `CannotInvestigateLocation` | contents | `LocationId` |
| `CannotLeavePlay` | 仅 tag | — |
| `CannotLeaveYourHand` | 仅 tag | — |
| `CannotMakeAttacksOfOpportunity` | 仅 tag | — |
| `CannotManipulateDeck` | 仅 tag | — |
| `CannotMove` | 仅 tag | — |
| `CannotMoveCluesFromHere` | 仅 tag | — |
| `CannotMoveExceptByScenarioCardEffects` | 仅 tag | — |
| `CannotMulligan` | 仅 tag | — |
| `CannotParleyWith` | contents | `EnemyMatcher` |
| `CannotPerformAction` | contents | `ActionTarget` |
| `CannotPerformSkillTest` | 仅 tag | — |
| `CannotPlaceClues` | 仅 tag | — |
| `CannotPlaceDoomOnThis` | 仅 tag | — |
| `CannotPlay` | contents | `CardMatcher` |
| `CannotPutIntoPlay` | contents | `CardMatcher` |
| `CannotReady` | 仅 tag | — |
| `CannotReceiveModifiersFromPlayerSources` | 仅 tag | — |
| `CannotRemoveDoomOnThis` | 仅 tag | — |
| `CannotReplaceWeaknesses` | 仅 tag | — |
| `CannotRevealCards` | 仅 tag | — |
| `CannotSealChaosToken` | contents | `ChaosTokenFace` |
| `CannotSpawnIn` | contents | `LocationMatcher` |
| `CannotSpendClues` | 仅 tag | — |
| `CannotSpendKeys` | 仅 tag | — |
| `CannotSpendLastActions` | contents | `Int` |
| `CannotTakeAction` | contents | `ActionTarget` |
| `CannotTakeControlOfClues` | 仅 tag | — |
| `CannotTakeHorror` | 仅 tag | — |
| `CannotTakeKeys` | 仅 tag | — |
| `CannotTriggerAbilityMatching` | contents | `AbilityMatcher` |
| `CannotTriggerFastAbilities` | 仅 tag | — |
| `CardSkillModifiersApplyToSkill` | contents 数组 | `CardId`，`SkillType`，`SkillType` |
| `CardsCannotLeaveYourDiscardPile` | 仅 tag | — |
| `ChangeChaosTokenModifier` | contents | `ChaosTokenModifier` |
| `ChangeRevealStrategy` | contents | `RevealStrategy` |
| `ChangeSpawnLocation` | contents 数组 | `LocationMatcher`，`LocationMatcher` |
| `ChangeSpawnWith` | contents 数组 | `InvestigatorId`，`SpawnAt` |
| `ChaosTokenFaceModifier` | contents | `[ChaosTokenFace]` |
| `ChaosTokenValueModifier` | contents | `Int` |
| `CheckHandSizeAfterDraw` | 仅 tag | — |
| `ChuckFergus2Modifier` | contents 数组 | `CardMatcher`，`Int` |
| `CommitCost` | contents | `Cost` |
| `ConcentrationLimit` | contents | `Int` |
| `ConcentrationNoDoubleNegative` | 仅 tag | — |
| `ConnectedToWhen` | contents 数组 | `LocationMatcher`，`LocationMatcher` |
| `ControlledAssetsCannotReady` | 仅 tag | — |
| `ControlledCardsCannotReady` | 仅 tag | — |
| `CountAllDoomInPlay` | 仅 tag | — |
| `CountsAsDifferentLocation` | 仅 tag | — |
| `CountsAsInvestigatorForHunterEnemies` | 仅 tag | — |
| `CriteriaModifier` | contents 数组 | `Criterion`，`ModifierType` |
| `DamageDealt` | contents | `Int` |
| `DamageDealtCalculation` | contents | `GameCalculation` |
| `DamageDealtToInvestigator` | contents | `Int` |
| `DamageTaken` | contents | `Int` |
| `DamageTakenFrom` | contents 数组 | `DamageEffectMatcher`，`Int` |
| `Difficulty` | contents | `Int` |
| `DiscoveredClues` | contents | `Int` |
| `DiscoveredCluesAt` | contents 数组 | `LocationId`，`Int` |
| `DoNotCollectResourcesDuringUpkeep` | 仅 tag | — |
| `DoNotDisengageEvaded` | 仅 tag | — |
| `DoNotDrawChaosTokensForSkillChecks` | 仅 tag | — |
| `DoNotDrawConnection` | contents | `SortedPair LocationId` |
| `DoNotExhaust` | 仅 tag | — |
| `DoNotExhaustEvaded` | 仅 tag | — |
| `DoNotRemoveDoom` | 仅 tag | — |
| `DoNotRevealAnotherChaosToken` | 仅 tag | — |
| `DoNotTakeUpSlot` | contents | `SlotType` |
| `DoNotTakeUpSlots` | 仅 tag | — |
| `DoesNotConnect` | 仅 tag | — |
| `DoesNotDamageOtherInvestigator` | 仅 tag | — |
| `DoesNotReadyDuringUpkeep` | 仅 tag | — |
| `DoomSubtracts` | 仅 tag | — |
| `DoomThresholdModifier` | contents | `Int` |
| `DoubleBaseSkillValue` | 仅 tag | — |
| `DoubleDifficulty` | 仅 tag | — |
| `DoubleModifiersOnChaosTokens` | 仅 tag | — |
| `DoubleNegativeModifiersOnChaosTokens` | 仅 tag | — |
| `DoubleSkillIcons` | 仅 tag | — |
| `DoubleSkillIconsOf` | contents | `[SkillIcon]` |
| `DoubleSuccess` | 仅 tag | — |
| `DrawAdditionalChaosTokens` | contents 数组 | `Int`，`AdditionalReveals` |
| `DrawEncounterCardsVia` | contents | `TargetMatcher` |
| `DrawGainsPeril` | 仅 tag | — |
| `DrawsEachEncounterCard` | 仅 tag | — |
| `DuringEnemyPhaseMustMoveToward` | contents | `Target` |
| `EffectsCannotBeCanceled` | 仅 tag | — |
| `EncounterCardDistancesAreBidirectional` | 仅 tag | — |
| `EnemyAttacksOverride` | contents | `InvestigatorMatcher` |
| `EnemyEngageActionCriteria` | contents | `CriteriaOverride` |
| `EnemyEvade` | contents | `Int` |
| `EnemyEvadeActionCriteria` | contents | `CriteriaOverride` |
| `EnemyEvadeWithMin` | contents 数组 | `Int`，`Min Int` |
| `EnemyFight` | contents | `Int` |
| `EnemyFightActionCriteria` | contents | `CriteriaOverride` |
| `EnemyFightWithMin` | contents 数组 | `Int`，`Min Int` |
| `EntersLocationNarratedAs` | contents | `Text` |
| `EntersPlayWithDoom` | contents | `Int` |
| `ExhaustIfDefeated` | 仅 tag | — |
| `ExtraResources` | contents | `Int` |
| `FailTies` | 仅 tag | — |
| `FewerActions` | contents | `Int` |
| `FewerMatchingIcons` | contents | `Int` |
| `FewerMatchingIconsPerCard` | contents | `Int` |
| `FewerSlots` | contents 数组 | `SlotType`，`Int` |
| `FightableEncounterTreachery` | contents | `Int` |
| `ForEach` | contents 数组 | `GameCalculation`，`[ModifierType]` |
| `ForMovementConnectedToWhen` | contents 数组 | `LocationMatcher`，`LocationMatcher` |
| `ForceConcealedPlacement` | contents | `Placement` |
| `ForcePatrol` | contents | `LocationMatcher` |
| `ForcePrey` | contents | `PreyMatcher` |
| `ForceSpawn` | contents | `SpawnAt` |
| `ForceSpawnLocation` | contents | `LocationMatcher` |
| `ForcedChaosTokenChange` | contents 数组 | `ChaosTokenFace`，`[ChaosTokenFace]` |
| `Foresight` | contents | `Text` |
| `GainVictory` | contents | `Int` |
| `GainsChaosTokenEffectsOf` | contents | `ChaosTokenFace` |
| `GiveAdditionalAction` | contents | `AdditionalAction` |
| `HandSize` | contents | `Int` |
| `HandSizeCardCount` | contents | `Int` |
| `HealHorrorAsIfOnInvestigator` | contents 数组 | `Target`，`Int` |
| `HealingTaken` | contents | `Int` |
| `HealthModifier` | contents | `Int` |
| `HealthModifierWithMin` | contents 数组 | `Int`，`Min Int` |
| `HealthNotReducedBelow` | contents | `Int` |
| `Hollow` | contents | `CardId` |
| `HorrorDealt` | contents | `Int` |
| `HorrorTaken` | contents | `Int` |
| `HunterConnectedTo` | contents | `LocationId` |
| `IfFailureModifier` | contents | `ModifierType` |
| `IfSuccessfulModifier` | contents | `ModifierType` |
| `IgnoreActionCost` | 仅 tag | — |
| `IgnoreAlert` | 仅 tag | — |
| `IgnoreAllCosts` | 仅 tag | — |
| `IgnoreAloof` | 仅 tag | — |
| `IgnoreAttacksOfOpportunity` | 仅 tag | — |
| `IgnoreChaosToken` | 仅 tag | — |
| `IgnoreChaosTokenEffects` | 仅 tag | — |
| `IgnoreChaosTokenModifier` | 仅 tag | — |
| `IgnoreChaosTokenSymbolEffects` | 仅 tag | — |
| `IgnoreCluesOnThis` | contents | `Int` |
| `IgnoreCommitOneRestriction` | 仅 tag | — |
| `IgnoreDoomOnThis` | contents | `Int` |
| `IgnoreEngagementRequirement` | 仅 tag | — |
| `IgnoreHandSizeReduction` | 仅 tag | — |
| `IgnoreLimit` | 仅 tag | — |
| `IgnoreOnSameLocation` | 仅 tag | — |
| `IgnorePlayableModifierContexts` | 仅 tag | — |
| `IgnoreRetaliate` | 仅 tag | — |
| `IgnoreRevelation` | 仅 tag | — |
| `IgnoreSkillBonusesFromAssets` | 仅 tag | — |
| `IgnoreText` | 仅 tag | — |
| `IgnoreTextOnLocation` | contents | `LocationMatcher` |
| `InVictoryDisplayForCountingVengeance` | 仅 tag | — |
| `IncreaseCostOf` | contents 数组 | `ExtendedCardMatcher`，`Int` |
| `InteractAsOneOf` | contents | `EnemyMatcher` |
| `InvestigateActionCriteria` | contents | `CriteriaOverride` |
| `InvestigatorModifier` | contents | `Text` |
| `IsEmptySpace` | 仅 tag | — |
| `IsPointOfDamage` | 仅 tag | — |
| `IsPointOfHorror` | 仅 tag | — |
| `IsSpirit` | contents | `InvestigatorId` |
| `KeepAssetsInExcessOfSlots` | 仅 tag | — |
| `KilledIfDefeated` | 仅 tag | — |
| `LeaveCardWhereItIs` | 仅 tag | — |
| `LookAtDepth` | contents | `Int` |
| `LosePatrol` | 仅 tag | — |
| `LoseVictory` | 仅 tag | — |
| `LosesConnectionSymbol` | contents | `LocationSymbol` |
| `MaxCluesDiscovered` | contents | `Int` |
| `MaxDamageTaken` | contents 数组 | `DamageEffectMatcher`，`Int` |
| `MaxHandSize` | contents | `Int` |
| `MayChooseNotToTakeUpkeepResources` | 仅 tag | — |
| `MayChooseToRemoveChaosToken` | contents | `InvestigatorId` |
| `MayIgnoreAttacksOfOpportunity` | 仅 tag | — |
| `MayIgnoreAttacksOfOpportunityOf` | contents | `EnemyMatcher` |
| `MayIgnoreLocationEffectsAndKeywords` | 仅 tag | — |
| `MetaModifier` | contents | `Value` |
| `ModifierIfSucceededBy` | contents 数组 | `Int`，`Modifier` |
| `MovesAsIfConnectedTo` | contents | `LocationMatcher` |
| `MovingToDoesNotProvokeAttacksOfOpportunity` | contents | `LocationMatcher` |
| `Mulligans` | contents | `Int` |
| `MustBeCommitted` | 仅 tag | — |
| `MustChooseEnemy` | contents | `EnemyMatcher` |
| `MustFight` | contents | `EnemyId` |
| `MustPerformAbilityIfCan` | contents | `AbilityRef` |
| `MustResolveAllOptions` | 仅 tag | — |
| `MustTakeAction` | contents | `ActionTarget` |
| `NegativeToPositive` | 仅 tag | — |
| `NoAdditionalCosts` | 仅 tag | — |
| `NoDamageDealt` | 仅 tag | — |
| `NoInitialSwarm` | 仅 tag | — |
| `NoMoreThanOneDamageOrHorrorAmongst` | contents | `AssetMatcher` |
| `NoStandardDamage` | 仅 tag | — |
| `NoSurge` | 仅 tag | — |
| `NonDirectDamageMustBeAssignToThisFirst` | 仅 tag | — |
| `NonDirectDamageMustBeAssignToThisN` | contents | `Int` |
| `NonDirectHorrorMustBeAssignToThisFirst` | 仅 tag | — |
| `NonTraitRestrictedModifier` | contents 数组 | `Trait`，`ModifierType` |
| `Omnipotent` | 仅 tag | — |
| `OnCommitCardModifier` | contents 数组 | `InvestigatorId`，`ExtendedCardMatcher`，`ModifierType` |
| `OnlyFirstCopyCardCountsTowardMaximumHandSize` | 仅 tag | — |
| `OtherDoomSubtracts` | 仅 tag | — |
| `OverwrittenSpawn` | contents | `SpawnAt` |
| `Persist` | 仅 tag | — |
| `PlaceOnBottomOfDeckInsteadOfDiscard` | 仅 tag | — |
| `PlaceUnderneathInsteadOfDiscard` | contents | `Target` |
| `PlaySource` | contents | `Source` |
| `PlayUnderControlOf` | contents | `InvestigatorId` |
| `PlayableCardOf` | contents 数组 | `InvestigatorId`，`Card` |
| `PlayableModifierContexts` | contents | `[(,) CardMatcher [ModifierType]]` |
| `ProvidesProxyUses` | contents 数组 | `UseType`，`UseType`，`Source` |
| `ProvidesUses` | contents 数组 | `UseType`，`Source` |
| `ReduceCostOf` | contents 数组 | `CardMatcher`，`Int` |
| `ReduceStartingCluesByHalf` | 仅 tag | — |
| `RemainingHealthCannotBeReducedBelow` | contents | `Int` |
| `RemoveConcealed` | 仅 tag | — |
| `RemoveFromGameInsteadOfDiscard` | 仅 tag | — |
| `RemoveFromGameInsteadOfExile` | 仅 tag | — |
| `RemoveKeyword` | contents | `Keyword` |
| `RemoveSkillIcons` | contents | `[SkillIcon]` |
| `RemoveTrait` | contents | `Trait` |
| `ReplaceAllSkillIconsWithWild` | 仅 tag | — |
| `ResolveEffectsAdditionalTimes` | contents | `Int` |
| `ResolveEffectsAgain` | 仅 tag | — |
| `ResolveEffectsAgainMatch` | contents | `CardMatcher` |
| `ResolveHunterTwice` | 仅 tag | — |
| `ResolvesFailedEffects` | 仅 tag | — |
| `ResumesSuspendedTurn` | 仅 tag | — |
| `ReturnBlessedToChaosBag` | 仅 tag | — |
| `ReturnCursedToChaosBag` | 仅 tag | — |
| `ReturnToHandAfterTest` | 仅 tag | — |
| `RevealAnotherChaosToken` | 仅 tag | — |
| `RevealChaosTokensBeforeCommittingCards` | 仅 tag | — |
| `RevelationModifier` | contents 数组 | `Source`，`ModifierType` |
| `SanityModifier` | contents | `Int` |
| `SanityNotReducedBelow` | contents | `Int` |
| `ScenarioModifier` | contents | `Text` |
| `ScenarioModifierValue` | contents 数组 | `Text`，`Value` |
| `SearchAllInvestigators` | 仅 tag | — |
| `SearchDepth` | contents | `Int` |
| `SearchIncludesDeckOf` | contents | `InvestigatorId` |
| `Semaphore` | 仅 tag | — |
| `SetAbilityCost` | contents | `Cost` |
| `SetAbilityCriteria` | contents | `CriteriaOverride` |
| `SetAfterPlay` | contents | `AfterPlayStrategy` |
| `SetAttackDamageStrategy` | contents | `DamageStrategy` |
| `SetDifficulty` | contents | `Int` |
| `SetShroud` | contents | `Int` |
| `SetSkillValue` | 同级字段 | `skillType :: SkillType`，`value :: Int` |
| `SharesSlotWith` | contents 数组 | `Int`，`CardMatcher` |
| `ShroudCannotBeReduced` | 仅 tag | — |
| `ShroudModifier` | contents | `Int` |
| `ShuffleDiscardOnlyAbove` | contents | `CardId` |
| `ShuffleIntoAnyDeckInsteadOfDiscard` | 仅 tag | — |
| `ShuffleIntoDeckInsteadOfDiscard` | 仅 tag | — |
| `SkillCannotBeIncreased` | contents | `SkillType` |
| `SkillIconsSubtract` | 仅 tag | — |
| `SkillModifier` | 同级字段 | `skillType :: SkillType`，`value :: Int` |
| `SkillModifiersAffectOtherSkill` | contents 数组 | `SkillType`，`SkillType` |
| `SkillTestAdvantage` | contents 数组 | `Int`，`Bool` |
| `SkillTestAutomaticallyFails` | 仅 tag | — |
| `SkillTestAutomaticallySucceeds` | 仅 tag | — |
| `SkillTestDisadvantage` | 仅 tag | — |
| `SkillTestResultValueModifier` | contents | `Int` |
| `SkillValueNotReducedBelow` | contents | `Int` |
| `SkipConcentrationTest` | 仅 tag | — |
| `SkipMythosPhaseStep` | contents | `MythosPhaseStep` |
| `SlotCanBe` | contents 数组 | `SlotType`，`SlotType` |
| `SlotCanBeFor` | contents 数组 | `SlotType`，`SlotType`，`CardMatcher` |
| `SpawnNonEliteAtConnectingInstead` | 仅 tag | — |
| `StartingClues` | contents | `Int` |
| `StartingHand` | contents | `Int` |
| `StartingResources` | contents | `Int` |
| `StartsInEncounterDeck` | contents | `EncounterCard` |
| `StayInVictory` | 仅 tag | — |
| `SwapFightAndEvade` | 仅 tag | — |
| `SwarmingValue` | contents | `Int` |
| `TakeUpFewerSlots` | contents 数组 | `SlotType`，`Int` |
| `TopCardOfDeckIsRevealed` | 仅 tag | — |
| `TopCardOfEncounterDeckIsRevealed` | 仅 tag | — |
| `TraitRestrictedModifier` | contents 数组 | `Trait`，`ModifierType` |
| `TreatAllDamageAsDirect` | 仅 tag | — |
| `TreatFullyFloodedAsPartiallyFlooded` | 仅 tag | — |
| `TreatLocationAsUnflooded` | 仅 tag | — |
| `TreatRevealedChaosTokenAs` | contents | `ChaosTokenFace` |
| `UIModifier` | contents | `UIModifier` |
| `UpgradeTargetIfAble` | contents | `Target` |
| `UpkeepResources` | contents | `Int` |
| `UseEncounterDeck` | contents | `ScenarioEncounterDeckKey` |
| `UseSkillInPlaceOf` | contents 数组 | `SkillType`，`SkillType` |
| `UseSkillInsteadOf` | contents 数组 | `SkillType`，`SkillType` |
| `VehicleCannotMove` | 仅 tag | — |
| `WaiveAbilityCost` | contents 数组 | `CardMatcher`，`Text`，`[Text]` |
| `WhileEnemyMovingModifier` | contents | `ModifierType` |
| `WillCancelHorror` | contents | `Int` |
| `XPModifier` | contents 数组 | `Text`，`Int` |

## ChaosBagMessage

子消息写入外层 `{"tag":"ChaosBagMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `AfterRevealChaosTokens_` | 仅 tag | — |
| `BeforeRevealChaosTokens_` | 仅 tag | — |
| `ChaosTokenCanceled_` | contents 数组 | `InvestigatorId`，`Source`，`ChaosToken` |
| `ChaosTokenIgnored_` | contents 数组 | `InvestigatorId`，`Source`，`ChaosToken` |
| `ChaosTokenSelected_` | contents 数组 | `InvestigatorId`，`Source`，`ChaosToken` |
| `ChooseChaosTokenGroups_` | contents 数组 | `Source`，`InvestigatorId`，`ChaosBagStep` |
| `DebugReturnChaosTokens_` | 仅 tag | — |
| `DebugRevealChaosTokens_` | contents 数组 | `InvestigatorId`，`Int` |
| `DebugSetForcedChaosTokenDraws_` | contents | `[ChaosTokenFace]` |
| `DrawChaosToken_` | contents 数组 | `InvestigatorId`，`ChaosToken` |
| `FinalizeRequestedChaosTokens_` | contents 数组 | `Source`，`Maybe InvestigatorId` |
| `ForceChaosTokenDrawToken_` | contents | `ChaosToken` |
| `ForceChaosTokenDraw_` | contents | `ChaosTokenFace` |
| `NextChaosBagStep_` | contents 数组 | `Source`，`Maybe InvestigatorId`，`RequestedChaosTokenStrategy` |
| `ObtainChaosToken_` | contents | `ChaosToken` |
| `RemoveChaosToken_` | contents | `ChaosTokenFace` |
| `ReplaceCurrentDraw_` | contents 数组 | `Source`，`InvestigatorId`，`ChaosBagStep` |
| `ReplaceEntireDraw_` | contents 数组 | `Source`，`InvestigatorId`，`ChaosBagStep` |
| `RequestChaosTokens_` | contents 数组 | `Source`，`Maybe InvestigatorId`，`RevealStrategy`，`RequestedChaosTokenStrategy` |
| `RequestedChaosTokens_` | contents 数组 | `Source`，`Maybe InvestigatorId`，`[ChaosToken]` |
| `ResetChaosTokens_` | contents | `Source` |
| `ResetTokenPool_` | 仅 tag | — |
| `ResolveChaosToken_` | contents 数组 | `ChaosToken`，`ChaosTokenFace`，`InvestigatorId` |
| `ReturnChaosTokensToPool_` | contents | `[ChaosToken]` |
| `ReturnChaosTokens_` | contents | `[ChaosToken]` |
| `RevealChaosToken_` | contents 数组 | `Source`，`InvestigatorId`，`ChaosToken` |
| `RunBag_` | contents 数组 | `Source`，`Maybe InvestigatorId`，`RequestedChaosTokenStrategy` |
| `RunDrawFromBag_` | contents 数组 | `Source`，`Maybe InvestigatorId`，`RequestedChaosTokenStrategy` |
| `SetCampaignChaosBag_` | contents | `[ChaosTokenFace]` |
| `SetChaosBagChoice_` | contents 数组 | `Source`，`InvestigatorId`，`ChaosBagStep` |
| `SetChaosTokensForScenario_` | 仅 tag | — |
| `SetChaosTokens_` | contents | `[ChaosTokenFace]` |
| `SilentRevealChaosToken_` | contents 数组 | `Source`，`InvestigatorId`，`ChaosToken` |
| `SwapChaosToken_` | contents 数组 | `ChaosTokenFace`，`ChaosTokenFace` |
| `TargetResolveChaosToken_` | contents 数组 | `Target`，`ChaosToken`，`ChaosTokenFace`，`InvestigatorId` |

## ClueMessage

子消息写入外层 `{"tag":"ClueMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `FlipClues_` | contents 数组 | `Target`，`Int` |
| `MoveAllCluesTo_` | contents 数组 | `Source`，`Target` |
| `PlaceCluesUpToClueValue_` | contents 数组 | `LocationId`，`Source`，`Int` |
| `RemoveAllClues_` | contents 数组 | `Source`，`Target` |

## DamageMessage

子消息写入外层 `{"tag":"DamageMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `Damaged_` | contents 数组 | `Target`，`DamageAssignment` |
| `DealDamage_` | contents 数组 | `Target`，`DamageAssignment` |
| `HealAllDamage_` | contents 数组 | `Target`，`Source` |
| `HealDamage_` | contents 数组 | `Target`，`Source`，`Int` |
| `PlaceAdditionalDamage_` | contents 数组 | `Target`，`Source`，`Int`，`Int` |

## DefeatMessage

子消息写入外层 `{"tag":"DefeatMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `AssetDefeated_` | contents 数组 | `Source`，`AssetId` |
| `CheckDefeated_` | contents 数组 | `Source`，`Target` |
| `DefeatEnemy_` | contents 数组 | `EnemyId`，`InvestigatorId`，`Source` |
| `Defeated_` | contents 数组 | `Target`，`CardId`，`Source`，`[Trait]` |
| `EnemyLocationDefeated_` | contents 数组 | `LocationId`，`CardId`，`Source`，`[Trait]` |

## DoomMessage

子消息写入外层 `{"tag":"DoomMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `FlipDoom_` | contents 数组 | `Target`，`Int` |
| `RemoveAllDoomFromPlay_` | contents | `RemoveDoomMatchers` |
| `RemoveAllDoom_` | contents 数组 | `Source`，`Target` |

## EnemyAttackMessage

子消息写入外层 `{"tag":"EnemyAttackMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `AfterEnemyAttack_` | contents 数组 | `EnemyId`，`[Message]` |
| `ChangeEnemyAttackDetails_` | contents 数组 | `EnemyId`，`EnemyAttackDetails` |
| `ChangeEnemyAttackTarget_` | contents 数组 | `EnemyId`，`Target` |
| `EnemiesAttack_` | 仅 tag | — |
| `EnemyAttackFromDiscard_` | contents 数组 | `InvestigatorId`，`Source`，`Card` |
| `EnemyAttackIfEngaged_` | contents 数组 | `EnemyId`，`Maybe InvestigatorId` |
| `EnemyAttack_` | contents | `EnemyAttackDetails` |
| `EnemyAttacks_` | contents | `[Message]` |
| `EnemyWillAttack_` | contents | `EnemyAttackDetails` |
| `FinishedEnemyAttacks_` | contents | `[EnemyId]` |
| `InitiateEnemyAttack_` | contents | `EnemyAttackDetails` |
| `PerformEnemyAttack_` | contents | `EnemyId` |
| `RelentlessEnemiesAttack_` | 仅 tag | — |

## EngageMessage

子消息写入外层 `{"tag":"EngageMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `CheckEnemyEngagement_` | contents | `InvestigatorId` |
| `ChooseEngageEnemy_` | contents 数组 | `InvestigatorId`，`Source`，`Maybe Target`，`EnemyMatcher`，`Bool` |
| `DisengageEnemyFromAll_` | contents | `EnemyId` |
| `DisengageEnemy_` | contents 数组 | `InvestigatorId`，`EnemyId` |
| `EnemyCheckEngagement_` | contents | `EnemyId` |
| `EnemyEngageInvestigator_` | contents 数组 | `EnemyId`，`InvestigatorId` |
| `EngageEnemy_` | contents 数组 | `InvestigatorId`，`EnemyId`，`Maybe Target`，`Bool` |

## EvadeMessage

子消息写入外层 `{"tag":"EvadeMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `AfterEvadeTarget_` | contents 数组 | `InvestigatorId`，`Target` |
| `ChooseEvadeEnemy_` | contents | `ChooseEvade` |
| `ChosenEvadeTarget_` | contents 数组 | `SkillTestId`，`Source`，`Target` |
| `EvadeTarget_` | contents 数组 | `SkillTestId`，`InvestigatorId`，`Target`，`Source`，`Maybe Target`，`SkillType`，`Bool` |
| `EvadedTarget_` | contents 数组 | `InvestigatorId`，`Target` |
| `TryEvadeTarget_` | contents 数组 | `SkillTestId`，`InvestigatorId`，`Target`，`Source`，`Maybe Target`，`SkillType` |

## ExhaustMessage

子消息写入外层 `{"tag":"ExhaustMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `Exhaust_` | contents | `Exhaustion Message` |
| `ReadyAlternative_` | contents 数组 | `Source`，`Target` |
| `ReadyExhausted_` | 仅 tag | — |
| `Ready_` | contents | `Target` |

## FightMessage

子消息写入外层 `{"tag":"FightMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `AttackTarget_` | contents 数组 | `Target`，`ChooseFight` |
| `ChooseFightEnemy_` | contents | `ChooseFight` |
| `FailedAttackTarget_` | contents 数组 | `InvestigatorId`，`Target` |
| `FightTarget_` | contents 数组 | `Target`，`ChooseFight` |

## HorrorMessage

子消息写入外层 `{"tag":"HorrorMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `CancelAssetHorror_` | contents 数组 | `AssetId`，`Source`，`Int` |
| `CancelHorror_` | contents 数组 | `InvestigatorId`，`Int` |
| `ExcessHealHorror_` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `HealAllHorror_` | contents 数组 | `Target`，`Source` |
| `HealHorror_` | contents 数组 | `Target`，`Source`，`Int` |

## HuntMessage

子消息写入外层 `{"tag":"HuntMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `EnemyMove_` | contents 数组 | `EnemyId`，`LocationId` |
| `ForcedMoveToward_` | contents 数组 | `Target`，`LocationMatcher` |
| `HandleElusive_` | contents | `EnemyId` |
| `HunterMove_` | contents | `EnemyId` |
| `HuntersMove_` | 仅 tag | — |
| `MoveToward_` | contents 数组 | `Target`，`LocationMatcher` |
| `MoveUntil_` | contents 数组 | `LocationId`，`Target` |
| `PatrolMove_` | contents 数组 | `EnemyId`，`LocationMatcher` |
| `WillMoveEnemy_` | contents 数组 | `EnemyId`，`Message` |

## InvestigatorMessage

子消息写入外层 `{"tag":"InvestigatorMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `BeforeCardCost_` | contents 数组 | `InvestigatorId`，`ActionStatus`，`[Window]`，`CardId` |
| `BeforePlayEvent_` | contents 数组 | `InvestigatorId`，`EventId`，`ActiveCostId` |
| `CreatePendingEvent_` | contents 数组 | `Card`，`InvestigatorId`，`EventId` |
| `Devour_` | contents | `InvestigatorId` |
| `Devoured_` | contents 数组 | `InvestigatorId`，`Card` |
| `FinishedEvent_` | contents | `EventId` |
| `HandleKilledOrInsaneInvestigators_` | 仅 tag | — |
| `InvestigatorAdjustAssetSlots_` | contents 数组 | `InvestigatorId`，`AssetId` |
| `InvestigatorAdjustSlot_` | contents 数组 | `InvestigatorId`，`Slot`，`SlotType`，`SlotType` |
| `InvestigatorAssignDamage_` | contents 数组 | `InvestigatorId`，`Source`，`DamageStrategy`，`Int`，`Int` |
| `InvestigatorClearUnusedAssetSlots_` | contents 数组 | `InvestigatorId`，`[AssetId]` |
| `InvestigatorCommittedCard_` | contents 数组 | `InvestigatorId`，`Card` |
| `InvestigatorCommittedSkill_` | contents 数组 | `InvestigatorId`，`SkillId` |
| `InvestigatorDamageEnemy_` | contents 数组 | `InvestigatorId`，`EnemyId`，`Source` |
| `InvestigatorDamageInvestigator_` | contents 数组 | `InvestigatorId`，`InvestigatorId` |
| `InvestigatorDamage_` | contents 数组 | `InvestigatorId`，`Source`，`Int`，`Int` |
| `InvestigatorDefeated_` | contents 数组 | `Source`，`InvestigatorId` |
| `InvestigatorDirectDamage_` | contents 数组 | `InvestigatorId`，`Source`，`Int`，`Int` |
| `InvestigatorDiscardAllClues_` | contents 数组 | `Source`，`InvestigatorId` |
| `InvestigatorDoAssignDamage_` | contents 数组 | `InvestigatorId`，`Source`，`DamageStrategy`，`AssetMatcher`，`Int`，`Int`，`[Target]`，`[Target]` |
| `InvestigatorDrawEnemy_` | contents 数组 | `InvestigatorId`，`EnemyId` |
| `InvestigatorDrewEncounterCardFrom_` | contents 数组 | `InvestigatorId`，`EncounterCard`，`Maybe DeckSignifier` |
| `InvestigatorDrewEncounterCard_` | contents 数组 | `InvestigatorId`，`EncounterCard` |
| `InvestigatorDrewPlayerCardFrom_` | contents 数组 | `InvestigatorId`，`PlayerCard`，`Maybe DeckSignifier`，`Maybe Source` |
| `InvestigatorEliminated_` | contents | `InvestigatorId` |
| `InvestigatorIsDefeated_` | contents 数组 | `Source`，`InvestigatorId` |
| `InvestigatorKilled_` | contents 数组 | `Source`，`InvestigatorId` |
| `InvestigatorMulligan_` | contents | `InvestigatorId` |
| `InvestigatorNoLongerDefeated_` | contents | `InvestigatorId` |
| `InvestigatorPlaceAllCluesOnLocation_` | contents 数组 | `InvestigatorId`，`Source` |
| `InvestigatorPlaceCluesOnLocation_` | contents 数组 | `InvestigatorId`，`Source`，`Int` |
| `InvestigatorPlayAsset_` | contents 数组 | `InvestigatorId`，`AssetId` |
| `InvestigatorPlayEvent_` | contents 数组 | `InvestigatorId`，`EventId`，`Maybe Target`，`[Window]`，`Zone` |
| `InvestigatorPlayedAsset_` | contents 数组 | `InvestigatorId`，`AssetId` |
| `InvestigatorResigned_` | contents | `InvestigatorId` |
| `InvestigatorSpecific_` | contents 数组 | `InvestigatorId`，`Text`，`Value` |
| `InvestigatorSpendClues_` | contents 数组 | `InvestigatorId`，`Int` |
| `InvestigatorWhenDefeated_` | contents 数组 | `Source`，`InvestigatorId` |
| `InvestigatorWhenEliminated_` | contents 数组 | `Source`，`InvestigatorId`，`Maybe Message` |
| `InvestigatorsMulligan_` | 仅 tag | — |
| `ResignWith_` | contents | `Target` |
| `Resign_` | contents | `InvestigatorId` |

## SealMessage

子消息写入外层 `{"tag":"SealMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `PlaceChaosToken_` | contents | `ChaosToken` |
| `PlacedChaosToken_` | contents 数组 | `ChaosToken`，`LocationId` |
| `RemoveAllChaosTokens_` | contents | `ChaosTokenFace` |
| `RemoveAllPlacedChaosTokens_` | contents | `ChaosTokenFace` |
| `RemovePlacedChaosToken_` | contents | `ChaosToken` |
| `SealChaosToken_` | contents | `ChaosToken` |
| `SealedChaosToken_` | contents 数组 | `ChaosToken`，`Maybe InvestigatorId`，`Target` |
| `SetChaosTokenAside_` | contents | `ChaosToken` |
| `UnsealChaosToken_` | contents | `ChaosToken` |

## SearchMessage

子消息写入外层 `{"tag":"SearchMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `CancelSearch_` | contents | `Target` |
| `ClearFound_` | contents | `Zone` |
| `FinishedSearch_` | 仅 tag | — |
| `FoundCards_` | contents | `Map Zone [Card]` |
| `PreSearchFound_` | contents 数组 | `InvestigatorId`，`Maybe Target`，`DeckSignifier`，`[Card]` |
| `ResolveSearch_` | contents | `Target` |
| `SearchCollectionForRandom_` | contents 数组 | `InvestigatorId`，`Source`，`CardMatcher` |
| `SearchEnded_` | contents | `Target` |
| `SearchFound_` | contents 数组 | `InvestigatorId`，`Target`，`DeckSignifier`，`[Card]` |
| `SearchNoneFound_` | contents 数组 | `InvestigatorId`，`Target` |
| `Search_` | contents | `Search` |
| `UpdateSearchReturnStrategy_` | contents 数组 | `InvestigatorId`，`Zone`，`ZoneReturnStrategy` |

## SkillTestMessage

子消息写入外层 `{"tag":"SkillTestMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `AbilityIsSkillTest_` | contents | `AbilityRef` |
| `AfterSkillTestEnds_` | contents 数组 | `Source`，`Target`，`SkillTestResult` |
| `AfterSkillTestOption_` | contents 数组 | `InvestigatorId`，`Text`，`[Message]` |
| `AfterSkillTestQuiet_` | contents | `[Message]` |
| `AfterThisTestResolves_` | contents 数组 | `SkillTestId`，`[Message]` |
| `BeforeSkillTest_` | contents | `SkillTestId` |
| `BeginSkillTestAfterFast_` | 仅 tag | — |
| `BeginSkillTestWithPreMessages'_` | contents 数组 | `[Message]`，`SkillTest` |
| `BeginSkillTestWithPreMessages_` | contents 数组 | `Bool`，`[Message]`，`SkillTest` |
| `ChangeSkillTestType_` | contents 数组 | `SkillTestType`，`SkillTestBaseValue` |
| `CollectSkillTestOptions_` | 仅 tag | — |
| `CommitCard_` | contents 数组 | `InvestigatorId`，`Card` |
| `CommitToSkillTest_` | contents 数组 | `SkillTestId`，`UI Message` |
| `EndSkillTestWindow_` | 仅 tag | — |
| `FailSkillTest_` | 仅 tag | — |
| `FailedSkillTest_` | contents 数组 | `InvestigatorId`，`Maybe Action`，`Source`，`Target`，`SkillTestType`，`Int` |
| `Failed_` | contents 数组 | `(,) Action Target`，`InvestigatorId`，`Source`，`Target`，`Int` |
| `IncreaseSkillTestDifficulty_` | contents | `Int` |
| `NextSkillTest_` | contents | `SkillTestId` |
| `NotifyResultAgain_` | contents | `Target` |
| `PassSkillTestBy_` | contents | `Int` |
| `PassSkillTest_` | 仅 tag | — |
| `PassedSkillTest_` | contents 数组 | `InvestigatorId`，`Maybe Action`，`Source`，`Target`，`SkillTestType`，`Int` |
| `RecalculateSkillTestResultsCanChangeAutomatic_` | contents | `Bool` |
| `RecalculateSkillTestResults_` | 仅 tag | — |
| `RepeatSkillTest_` | contents 数组 | `SkillTestId`，`SkillTestId` |
| `ReplaceSkillTestSkill_` | contents 数组 | `FromSkillType`，`ToSkillType` |
| `RerunSkillTest_` | 仅 tag | — |
| `ResolveHauntedAbilities_` | contents 数组 | `InvestigatorId`，`LocationId` |
| `RestoreSkillTestForWindow_` | contents | `Maybe SkillTest` |
| `ReturnSkillTestRevealedChaosTokens_` | 仅 tag | — |
| `RevealSkillTestChaosTokensAgain_` | contents | `InvestigatorId` |
| `RevealSkillTestChaosTokens_` | contents | `InvestigatorId` |
| `RevelationSkillTest_` | contents 数组 | `SkillTestId`，`InvestigatorId`，`Source`，`SkillType`，`SkillTestDifficulty` |
| `RunSkillTest_` | contents | `InvestigatorId` |
| `SetSkillTestResolveFailureInvestigator_` | contents | `InvestigatorId` |
| `SetSkillTestTarget_` | contents | `Target` |
| `SkillTestApplyResultsAfter_` | 仅 tag | — |
| `SkillTestApplyResults_` | 仅 tag | — |
| `SkillTestAsk_` | contents | `Message` |
| `SkillTestCommitCard_` | contents 数组 | `InvestigatorId`，`Card` |
| `SkillTestEnded_` | contents | `SkillTestId` |
| `SkillTestEnds_` | contents 数组 | `SkillTestId`，`InvestigatorId`，`Source` |
| `SkillTestResultOption_` | contents | `SkillTestOption` |
| `SkillTestResultOptions_` | contents | `[SkillTestOption]` |
| `SkillTestResults_` | contents | `SkillTestResultsData` |
| `SkillTestUncommitCard_` | contents 数组 | `InvestigatorId`，`Card` |
| `StartSkillTest_` | contents | `InvestigatorId` |
| `Successful_` | contents 数组 | `(,) Action Target`，`InvestigatorId`，`Source`，`Target`，`Int` |
| `TriggerSkillTest_` | contents | `InvestigatorId` |

## SpawnMessage

子消息写入外层 `{"tag":"SpawnMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `EnemyEnteredFollowing_` | contents 数组 | `InvestigatorId`，`EnemyId`，`LocationId` |
| `EnemyEntered_` | contents 数组 | `EnemyId`，`LocationId` |
| `EnemySpawnAtLocationMatching_` | contents 数组 | `Maybe InvestigatorId`，`LocationMatcher`，`EnemyId` |
| `EnemySpawnEngagedWithPrey_` | contents | `EnemyId` |
| `EnemySpawnEngagedWith_` | contents 数组 | `EnemyId`，`InvestigatorMatcher` |
| `EnemySpawnFromOutOfPlay_` | contents 数组 | `OutOfPlayZone`，`Maybe InvestigatorId`，`LocationId`，`EnemyId` |
| `EnemySpawn_` | contents | `SpawnDetails` |
| `EnemySpawned_` | contents | `SpawnDetails` |

## StoryMessage

子消息写入外层 `{"tag":"StoryMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `PlaceStory` | contents 数组 | `Card`，`Placement` |
| `ReadStory` | contents 数组 | `InvestigatorId`，`Card`，`StoryMode`，`Maybe Target` |
| `ReadStoryWithPlacement` | contents 数组 | `InvestigatorId`，`Card`，`StoryMode`，`Maybe Target`，`Placement` |
| `RemoveStory` | contents | `StoryId` |
| `ResolveStory` | contents 数组 | `InvestigatorId`，`StoryMode`，`StoryId` |
| `ResolvedStory` | contents 数组 | `InvestigatorId`，`StoryMode`，`StoryId` |

## TokenMessage

子消息写入外层 `{"tag":"TokenMessage","contents":…}` 的 `contents`，保留内层 tag 的末尾下划线。

| tag | 参数位置 | 参数类型与顺序 |
| --- | --- | --- |
| `ClearTokens_` | contents | `Target` |
| `MoveTokensNoDefeated_` | contents 数组 | `Source`，`Source`，`Target`，`Token`，`Int` |
| `MoveTokens_` | contents 数组 | `Source`，`Source`，`Target`，`Token`，`Int` |
| `PlaceTokens_` | contents 数组 | `Source`，`Target`，`Token`，`Int` |
| `RemoveAllTokens_` | contents 数组 | `Source`，`Target` |
| `RemoveTokens_` | contents 数组 | `Source`，`Target`，`Token`，`Int` |
