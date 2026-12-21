# 开发版 Mod 支援翻面和同名牌张数

## 翻面

JSON 支援在自己的能力 `steps` 里写 `{"flipAsset":{}}`。每次执行切换一次。指定其他支援时，传入目标对象，例如

```json
{"flipAsset":{"investigator":"$iid","target":{"tag":"AssetTarget","contents":"$aid"}}}
```

省略时使用当前能力的 `$iid` 和 `$target`。在没有 `$iid` 的处理器中须显式传入调查员。加载器将其转换为核心消息 `Flip`，来源为 `$source`。卡图背面用 `artBack`。翻面不替换实体，也不自动替换能力。可用 `{"if":{"eq":["$flipped",true]},"then":[...],"else":[...]}` 在后续能力中按面结算。当前步骤里的消息排队执行，同一批步骤读取的仍是翻面前的值。入梦继续用 `flipFacedown`。

## 放宽本卡张数

在 Mod 卡对象上与 `front`、`catalog` 同级写 `"unlimitedCopies":true`。保留原有 `deck_limit`、`quantity` 和多重标记。仅用于有非负整数 `catalog.xp` 和正数 `catalog.deck_limit` 的支援、事件、技能。省略或写 false 保持原规则。

工坊显示 ∞。开发版按核心输入边界每卡号最多 100 张处理。牌组总张数、经验、特殊限一规则仍生效。同名不同等级合并校验仍取最小上限，需要一起放开的版本均须声明。此字段不改官方卡，不提供调查员指定其他牌的豁免。
