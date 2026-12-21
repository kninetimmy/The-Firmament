import assert from "node:assert/strict";
import test from "node:test";
import { cropHistory } from "../src/observer/crop-storage.ts";

const people = [{ name: "Dara" }, { name: "Dina" }];
const crop = { storedBy: 0, storedAt: 149, growerId: 1, sownAt: 125, sawSpoilageAt: 124 };
const stored = { personId: 0, tick: 149, code: "StoredCrop", crop };
const wage = {
  tick: 157,
  personId: 1,
  code: "PreservedStock",
  dryingJob: { wage: { food: { crop } }, stock: { food: {} } },
};
const meal = { tick: 158, personId: 1, code: "CampMeal", kind: "Ate from camp", crop };

test("A crop links to the witnessed loss, grower, wage and meal as each becomes visible", () => {
  const events = [stored, wage, meal];
  const before = cropHistory({ people, tick: 149 }, events);
  assert.deepEqual(before(stored), [
    { label: "Earlier loss · Dara", hour: 124, id: 0 },
    { label: "Row sown · Dina", hour: 125, id: 1 },
  ]);
  assert.equal(before(meal), undefined);
  const after = cropHistory({ people, tick: 158 }, events);
  assert.deepEqual(after(stored).slice(2), [
    { label: "Drying wage · Dina", hour: 157, id: 1 },
    { label: "Ate from camp · Dina", hour: 158, id: 1 },
  ]);
  assert.deepEqual(after(meal), [{ label: "Stored crop · Dara", hour: 149, id: 0 }]);
  assert.equal(after(wage), undefined);
});

test("Separate portions of one row keep their own outcomes", () => {
  const other = { ...crop, storedAt: 150 };
  const loss = { tick: 190, personId: 0, code: "CampLoss", kind: "Camp food spoiled", crop: other };
  const links = cropHistory({ people, tick: 190 }, [stored, meal, loss]);
  assert.deepEqual(links({ ...stored, tick: 150, crop: other }).slice(2), [
    { label: "Camp food spoiled · Dara", hour: 190, id: 0 },
  ]);
  assert.equal(links(stored).length, 3);
});
