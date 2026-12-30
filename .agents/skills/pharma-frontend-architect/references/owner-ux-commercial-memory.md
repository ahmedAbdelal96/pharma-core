# Owner UX and commercial-memory rules

These are Ahmed's product rules for his own pharmacy. They outrank generic ERP
habits. The goal is not more features; it is improving the existing platform so
the employee sees a fast, calm screen while correctness lives in the backend.

For Ahmed's full detailed explanation, numeric examples, cross-rule links,
unresolved points, and his original wording verbatim, read
`owner-requirements-detailed-ar.md` in this references directory. That detailed
record is the source to consult before asking Ahmed about a settled rule.

## The employee must not retype known data

- If the database already knows a value, show it prefilled. The employee edits
  only when reality changed.
- Item, customer, supplier, and similar lookup fields are searchable
  comboboxes, not plain selects and not barcode-only fields.
- Typing one or two letters narrows results immediately; show a short useful
  list (about 15-20), support keyboard selection, and accept barcode scans in
  the same field where the workflow uses items.
- Search must match the way pharmacy staff actually type: Arabic name,
  English name, barcode/code, and useful fragments. Preserve the selected
  label while searching again.
- After adding a line, return focus to the item search so the next item can be
  scanned or typed without touching the mouse.

## Quick item creation inside purchases

- If a purchase invoice contains a new item, a button opens a focused modal
  over the purchase screen, with the invoice still behind it. The employee
  enters the item data and price in that modal, saves, and the item is added
  directly to the purchase invoice without leaving or losing it. Ask only for the
  minimum needed to work correctly: name, barcode if present, flexible units
  and composition, and full-unit public price. Check barcode/name duplicates
  before creating. After saving, return to the same purchase line with the
  item selected and focus ready for quantity/discount entry.

## Supplier-item commercial memory

- Price semantics are confirmed: the printed/public box price is the base.
  A 100 EGP box bought at a 20% supplier discount costs 80 EGP net; selling
  it at 100 EGP gives 20 EGP gross profit before other costs. In general:
  `net cost = box/public price × (1 - discount percentage)`.
- Medicines and cosmetics/shampoo use this same unified price-and-discount
  model. Do not create a separate commercial logic for cosmetics.

- A purchase invoice starts by choosing the supplier. From that moment, item
  lookup is supplier-aware.
- When an item is scanned or selected in a purchase invoice, automatically
  bring the item's current box/list price and the last discount percentage for
  that exact supplier-item pair. Do not make the employee remember or retype
  either value.
- The employee may change the price (for example, the printed box price rose)
  or the discount percentage for this invoice. Saving/posting the purchase
  updates the supplier-item last price/discount used next time.
- A different supplier may have a different last discount for the same item;
  never overwrite one supplier's terms with another supplier's terms.
- Show the resulting net unit cost and line total immediately, calculated by
  the backend contract, without asking the employee to calculate.

## Flexible units and automatic unit prices

- Units are defined per item from largest to smallest and are not fixed as
  box/strip/tablet. Examples: box -> strips -> tablets, effervescent box ->
  sachets, syrup bottle as a single unit, and jar -> tablets.
- The barcode is usually only on the full box, so scanning defaults to the
  largest/full unit; the employee changes the line to a smaller unit when
  needed. Optional unit-specific barcodes may exist, but must not complicate
  the normal full-box scan.
- Purchase and sale default to the largest/full unit. The employee can change
  the line to any defined smaller unit, including buying a strip or selling
  individual tablets/sachets.
- Changing the unit instantly changes the displayed price automatically from
  the full-unit price and composition counts (for example, a 100 EGP box with
  two strips shows 50 EGP per strip). The employee must never use a
  calculator or retype a derivable unit price.
- Keep derived smaller-unit prices exact internally; round only the payable
  invoice line total to the nearest piaster. For a 100 EGP box with 3 strips:
  1 strip = 33.33 EGP, 2 strips = 66.67 EGP, 3 strips = exactly 100 EGP.
  Do not round the unit price first and then multiply.
- The owner may set a fixed manual price for a smaller unit (for example, a
  40 EGP strip while the full box is 100 EGP). A fixed price must not change
  silently when the full-unit price changes; warn that it differs from the
  automatic calculation. Derived prices update automatically.
- Stock must stay coherent across units. After selling 10 tablets from a
  100-tablet jar, the remainder is 90 tablets / 0.9 jar; asking to sell a
  full jar must show that only the remainder is available rather than
  pretending a whole jar exists or hiding the stock in a separate unit silo.

## Expiry handling

- Item setup has one clear checkbox: whether this item is handled by expiry
  date. The same unified item structure serves medicines, cosmetics/shampoo,
  and supplies; the checkbox controls behavior.
- If expiry handling is on, every purchase line for that item must have an
  expiry date. The purchase invoice cannot save while any such line is
  missing expiry; highlight the exact missing lines and take the employee to
  them. If expiry handling is off, never force an expiry date.
- Expiry is a full day/month/year date. If the box only shows month/year
  (for example 05/2028), the user is free to enter a valid day in that month;
  do not force a month/year-only field or an invalid zero day.
- Batch number is optional; do not block purchase entry for it.
- Expiry reports are operationally critical. Support period reporting such as
  items expiring in the next six months, with quantities and batches, so the
  owner can remove, return, or dispose of stock before expiry and avoid
  expired medicine being found during inspection.

## Purchase-line essentials and automatic recalculation

- The item's fixed unique internal ID/code is never typed by the employee.
  Scanning the barcode brings the item; if there is no barcode or it is not
  registered, the employee types the name in the searchable combobox.
- Keep only the essentials in front of the employee on a purchase line:
  quantity, expiry when the item requires it, sale/box price, discount
  percentage, and purchase price/cost. Everything else is optional and must
  not slow the normal path. Batch number is optional and little used. Taxes
  are not part of the owner's current workflow; any tax capability is
  optional and hidden from the normal path.
- Bonus quantity is optional but visible on the purchase line. Enter it like
  a normal item with the same sale price/discount terms, never as a zero-cost
  special case on the employee screen. Supplier payable covers only the paid
  quantity: buy 10 at 80 EGP plus 2 bonus means stock increases by 12 while
  payable remains 800 EGP. The backend must reconcile total inventory
  cost/profit to the amount actually payable without exposing that complexity
  to the employee.
- Purchase price/cost is calculated automatically and recalculated instantly
  on screen whenever sale price or discount changes. Examples: 100 EGP at
  20% shows 80 EGP; changing sale price to 200 EGP at 20% shows 160 EGP;
  changing discount to 10% on 100 EGP shows 90 EGP. The employee does not
  type purchase price in the normal path.

## Purchase payment default and supplier balance

- Purchases default to deferred/credit (آجل). The owner mostly buys on
  credit and settles suppliers later, weekly or monthly, through accounts.
  Cash or partial payment is a flexible alternative, not the default.
- As soon as a supplier is selected, show the amount already owed to that
  supplier and, beside it, the balance after this invoice, updating as lines
  are entered.
- A cash purchase still appears in the supplier's account/history as an
  invoice settled immediately; it does not increase the outstanding balance.

## Purchase save and hold

- Purchase entry has two actions only: **حفظ** and **تعليق الفاتورة**.
- حفظ posts everything in one operation: stock enters inventory and the
  amount enters the supplier account. No draft, approval, or separate
  receiving workflow in the normal path.
- تعليق الفاتورة holds an incomplete invoice, or one waiting for owner
  review, with no stock effect and no supplier-account effect. A held invoice
  can be reopened, edited by adding/removing items, saved, or deleted
  entirely.
- A saved purchase invoice can be edited directly only with permission.
  Every edit is audited with who changed what and when. The backend adjusts
  stock and supplier account safely; it never silently rewrites history.

## Sales payment default and customer balance

- Sales can be cash or credit; keep flexibility in every case.
- With no customer selected, the default is cash.
- Selecting a customer immediately shows whether that customer owes the
  pharmacy or has credit with it, and switches the payment select to credit
  by default. A selected customer usually means a credit sale or an existing
  account balance.
- The employee can still change a selected customer's sale to cash, so the
  customer's purchases remain recorded for monthly history even when paid.
- Record the payment destination/method, including cash drawer, Instapay, or
  Vodafone Cash, so the owner knows where each amount went.

## Sales printing

- Settings has one simple checkbox: print sales invoices or not.
- If enabled, every saved sale prints automatically. If the printer is
  disconnected, the sale still completes; printing failure must not block or
  error the sale workflow.
- If disabled, saved sales do not print.
- The sale screen has both **حفظ** and **حفظ وطباعة**, so one exceptional
  invoice can print even when automatic printing is off.

## Held sales invoices

- Sales invoices can be held (**تعليق فاتورة البيع**), for example when the
  customer does not have the money yet or the order is incomplete.
- Held sales appear in a list and can be reopened, edited, completed and
  saved, or cancelled.
- Holding, editing, and cancelling are all recorded for the owner.

## Sales discount limits and additional charges

- A sale invoice discount can be entered by percentage or by EGP amount.
- The owner sets each user's maximum discount percentage and maximum discount
  amount in that user's profile/permissions. The system reads the current
  user's limits itself and rejects any discount above them with a clear
  message; the employee cannot bypass the limit from the sale screen.
- A sale invoice can have additional charges, for example an injection or
  service fee added to the invoice total.

## Sales returns

- Scanning/searching an item in the return screen shows the sale invoices
  containing it, so the employee can choose the original invoice.
- A return can also be done without an invoice when the item is known to
  have come from this pharmacy, for example the pharmacy barcode label is on
  it. Do not block the customer operation because the invoice was not found.
- By default an employee can return only sales they personally made. A
  separate permission allows returning any employee's sale.
- Return value uses the actual amount paid after discount: a 100 EGP box
  sold at 10% discount returns at 90 EGP, not 100 EGP.
- The return unit can be changed to a smaller unit. One strip from a
  two-strip 100 EGP box returns at 50 EGP, or 45 EGP if that box was sold
  for 90 EGP after discount.

## Stocktaking

- Create a stocktake process with two kinds: random/partial stocktake for a
  few selected items, and full periodic stocktake for all pharmacy items.
- Find the item by barcode scan or searchable combobox, with the same
  flexibility as sales and purchases.
- For an expiry-handled item, show expected stock as lines by expiry date
  with a clear total. Example: 2 boxes expiring 05/2028, 2 expiring 05/2027,
  and 2 expiring 12/2028, total 6 boxes.
- Quantity and expiry date are edited directly in those same rows, very
  quickly, with no separate add-date flow. If the shelf actually has 4 boxes,
  the user can leave 2 on the first expiry line, 2 on the second, write 0 on
  the third, then press save. Actual expiry dates may match or differ from
  the expected lines, so the date in the row must be editable too.
- Saving a difference shows a simple confirmation modal with before and
  after, for example “you had 6 and now have 4.” Confirming saves and adjusts
  stock immediately.
- Count in natural units, not only full boxes: for example 3 boxes, 2 strips,
  and 4 tablets. The system converts using the item's flexible unit
  composition. The employee must be able to enter everything actually
  present at every unit level, for example two boxes and a strip; never block
  a partial quantity.
- Sales continue normally during stocktaking. Saving one counted item posts
  that item's stock immediately, even if the overall stocktake is unfinished;
  counting five items today updates those five without finishing the whole
  pharmacy count.
- The item movement page records the stocktake operation, its date, and
  quantity before and after. The audit identifies the employee behind every
  operation: purchase entry, sales, edits, quantity or price changes, and
  stocktaking, so the owner can detect theft or manipulation.

## Accounts flexibility, deposits, and optional limits

- Flexibility is the global settled rule; do not re-ask it as a binary
  choice. A customer account accepts any amount: partial, full, or more than
  owed. Owing 1,000 EGP and paying 1,500 EGP leaves 500 EGP credit for later
  purchases.
- «توريد فلوس»: a customer with zero balance can deposit money, for example
  1,000 EGP, becoming creditor for that amount and using it later.
- Optional maximum balance per profile: for example a customer must not owe
  more than 10,000 EGP, or Ahmed must not owe a supplier more than 100,000
  EGP. No maximum set means open/unlimited; never block work for a missing
  limit.
- If a set limit would be exceeded, warn with the resulting balance, for
  example limit 10,000 EGP and balance would become 10,500 EGP. Ahmed can
  hold the invoice, open Customers, raise the limit to 11,000 EGP, return to
  the held invoice, and save successfully. If the sale is not wanted or the
  present employee cannot raise the limit, the limit stays and the credit
  sale does not proceed beyond it.

## Shift closing and drawer money

- Shift closing is a simple screen recording how much money was last in the
  drawer. That final amount is the most important field, even if the
  employee's number is wrong, so the owner can review handovers.
- Example: an employee leaves at 4 p.m. having left 1,000 EGP; the next
  employee records on opening that he found 1,000 EGP. A third employee
  records his own opening amount the same way.
- Forgetting to close the shift in the system is allowed flexibly; the shift
  simply closes, the owner can see the omission and remind the employee, and
  the next opening amount still shows what was found.
- Opening/closing drawer numbers are owner-review observations, not
  accounting entries.

## Expenses from drawer or safe

- Expenses are ordinary and simple. Record the expense type, amount, and
  exactly where the money came from: the working cash drawer or the separate
  pharmacy safe.
- The safe balance is recorded, for example 10,000 EGP; paying 500 EGP
  electricity from it records that source. Rent such as 3,000 EGP can be paid
  from the safe or the working drawer.
- Expense type is chosen from a combobox. Ahmed manages expense types on
  their own screen, adding the types he wants.

## Exact box/batch cost, returns, and profit

- Every received box/batch keeps its actual supplier, purchase invoice/line,
  list price, discount percentage, net cost, expiry, and batch identity.
- Identical items bought at different discounts are not financially identical.
  Selling or returning a specific received quantity must use its actual cost
  layer/terms, not a blended guess, so profit and supplier return value are
  true for that box/batch.
- Purchase returns must surface the original supplier terms automatically.
- Sale screens/invoices should show invoice profit when cost is known, and
  purchase screens should show an overview such as list/sale value, net
  purchase value, and overall discount. This is owner visibility, not extra
  employee data entry. Hide sensitive cost/profit from roles that should not
  see it.

## Simplicity and owner visibility

- Design for a pharmacy with two or three employees. Do not expose internal
  stock identities, approval chains, or accounting mechanics as routine steps
  when the backend can resolve them safely.
- Keep auditability in the background: who did what, when, and before/after
  for sensitive changes must be available to the owner without slowing the
  employee's normal operation.
- Preserve e-stock migration compatibility. Ahmed designed PharmaCore around
  the old database and has already tried moving it; do not break that path for
  a cleaner-looking model.
- Judge every screen by three questions: How many steps? What mistake can the
  employee make? What will the owner see afterward?
