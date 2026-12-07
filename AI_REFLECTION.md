# AI Reflection

Claude correctly saw that shipping was more complex than the discount calculation, so it was the right place to start. It moved the India, US and GB shipping rules into separate strategy classes, which made each country's rules easier to read and test on their own.

I did not accept everything Claude suggested. It proposed an extra constructor, but I pushed back because that would have configured the strategies in two places. I also asked for the supported-country validation to come from the registered strategies instead of a hardcoded list of country names. After Claude's refactoring, all 30 original tests passed.

Copilot was less reliable. It suggested a ValidationFailed result type that does not exist, which caused a compilation error. I changed it to OrderCreationResult.Invalid. Another test failed because its expected email message did not match the actual message. That reminded me to check every assertion against the original behaviour instead of trusting generated code.

This refactoring still has risks. If a shipping threshold is wrong by even one cent, for example 999.99 compared with 1000, customers could be charged the wrong fee without anyone noticing. If a strategy is not registered in dependency injection, that country stops being supported and valid orders start failing validation. Boundary tests and a test that checks the registered countries help catch both problems.

If I had to investigate a production issue at 2 AM, I would use Claude Code. It can read across the controller, service, strategies and DI setup, follow the whole flow and explain the likely cause. Copilot is more useful when I already know what I need, such as writing a focused test for one validation rule. I would use both tools, but I would still review and run everything myself.
