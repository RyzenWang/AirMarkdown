---
title: AirMarkdown 支持示例
tags: [demo, markdown, 0.3]
---

# AirMarkdown 支持示例

这段包含行内元素:**粗体**、*斜体*、~~删除线~~、`行内代码`、[行内链接](https://example.com)、[带标题的链接](https://example.com "示例标题")、[参考式链接][markdig]、自动链接 <https://example.com>、邮箱 <hello@example.com>、转义 \*不是斜体\*、实体 &copy;、==高亮==、^上标^、~下标~、++插入++、Emoji :smile:,以及脚注引用[^1]。

硬换行在行尾留两个空格:  
这一行是硬换行的第二行。

软换行
在段落里换行,预览里也会换行。

## 快速导航

- [标题](#标题)
- [列表](#列表)
- [引用与提示](#引用与提示)
- [表格](#表格)
- [代码高亮](#代码高亮)
- [图片](#图片)
- [脚注](#脚注)
- [定义列表](#定义列表)

## 标题

### 三级标题

#### 四级标题

##### 五级标题

###### 六级标题

Setext 一级标题
===============

Setext 二级标题
---------------

## 列表

- 无序列表项
- 第二项
  - 嵌套二层
    - 嵌套三层
- 松散项的第一段

  松散项的第二个段落

3. 有序列表从 3 开始
4. 第四项

- [x] 已完成的任务
- [ ] 未完成的任务

## 引用与提示

> 普通引用第一段
>
> > 嵌套引用
>
> - 引用里的列表项

> [!NOTE]
> 这是 NOTE 提示。

> [!TIP]
> 这是 TIP 提示。

> [!IMPORTANT]
> 这是 IMPORTANT 提示。

> [!WARNING]
> 这是 WARNING 提示。

> [!CAUTION]
> 这是 CAUTION 提示。

## 表格

| 左对齐 | 居中 | 右对齐 |
|:--|:--:|--:|
| **粗体** | `代码` | 1 |
| [链接](https://example.com) | a | 2 |

## 代码高亮

```csharp
public static class Hello { public static string Name => "world"; }
```

```json
{"name": "AirMarkdown", "version": "0.3.0"}
```

```javascript
const name = "AirMarkdown"; // comment
```

```typescript
const version: string = "0.3.0";
```

```html
<div class="note">hello</div>
```

```xml
<root attribute="value" />
```

```css
body { color: #1d232c; }
```

```bash
echo "hello" # comment
```

```python
print("hello")  # comment
```

```sql
SELECT name FROM documents WHERE id = 1;
```

```markdown
# heading in markdown
```

```yaml
title: demo # comment
count: 3
```

```toml
title = "demo"
```

```rust
fn main() { let value = 1; }
```

```go
func main() { fmt.Println("hello") }
```

```java
class Demo { int value = 1; }
```

```kotlin
fun main() { println("hello") }
```

```swift
let value = 1
```

```php
<?php echo "hello"; ?>
```

```ruby
puts "hello"
```

```c
int main(void) { return 0; }
```

```cpp
#include <iostream>
int main() { std::cout << "hello"; }
```

```powershell
Get-ChildItem | Where-Object { $_.Name -like "*.md" }
```

```dockerfile
FROM alpine:3.20
RUN echo hello
```

```ini
[settings]
theme = dark
```

```diff
diff --git a/doc.md b/doc.md
@@ -1 +1 @@
- old line
+ new line
```

## 图片

整段只有一张图片时按图片块显示,可以用 `{width=… height=… align=…}` 控制尺寸和对齐(宽度支持像素或百分比):

![示例图片](image.png){width=50% height=120 align=center}

段落里的行内图片 ![小图](image.png) 会显示为缩略图。

包在链接里的图片可以点击:

[![可点击图片](image.png){width=120}](https://example.com)

远程图片指向 example.com,加载失败时会显示占位符:

![远程图片](https://example.com/image.png)

绝对路径和 `file://` 图片也支持,但需要本机文件,这里省略实际路径。

## 脚注

这里引用第一条脚注[^1],这里引用第二条[^2]。

## 定义列表

术语一
: 第一条定义
: 第二条定义

术语二
: 另一条定义

    - 定义里的列表项
    - 第二项

## 其他语法

分隔线:

---

HTML 块按源码显示:

<div>这是一个 HTML 块</div>

行内 HTML 支持 <mark>高亮</mark>、<kbd>Ctrl</kbd>、H<sub>2</sub>O、x<sup>2</sup>、<u>下划线</u>、<s>删除</s>；未知标签 <span>raw</span> 仍按源码显示。

HTML 注释不会显示:

<!-- 这段注释在预览里看不到 -->

## 数学公式与 Mermaid

行内数学公式：$E = mc^2$。

块级数学公式：

```math
a^2 + b^2 = c^2
```

以及 Mermaid 图表：

```mermaid
graph TD
    A --> B
```

结束。

[^1]: 第一条脚注的内容。

    - 脚注里的列表项

[^2]: 第二条脚注的内容。

[markdig]: https://github.com/xoofx/markdig
