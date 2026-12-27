import { Container, Graphics } from "pixi.js";
import { tile } from "./art";
import { circumference, longitude } from "./frontier";
import { alive, type Person } from "./model";

export function atSea({ at, crossing }: Person) {
  if (!crossing || (crossing.landedAt != null && !crossing.returning)) return false;
  if (crossing.supplyShore?.x === at.x && crossing.supplyShore.y === at.y) return false;
  return at.x !== crossing.launch.x || at.y !== crossing.launch.y;
}

// Both watches carry the same manifest. Draw one hull, even if only the mate survives.
export function crewAtSea(p: Person, people: Person[]) {
  if (!p.crossing || !atSea(p)) return;
  const { leaderId, mateId, since } = p.crossing;
  const other = people[p.id === leaderId ? mateId : leaderId];
  const paired =
    other.crossing?.since === since &&
    alive(other) &&
    other.at.x === p.at.x &&
    other.at.y === p.at.y;
  return { captainId: paired ? leaderId : p.id, paired };
}

// The sharpened bow of the one-person hull points along the course.
export function boat(timber: boolean) {
  const body = new Container();
  const wake = body
    .addChild(new Graphics())
    .moveTo(-10, -3)
    .lineTo(-18, -5)
    .lineTo(-21, -4)
    .moveTo(-10, 3)
    .lineTo(-18, 5)
    .lineTo(-21, 4)
    .stroke({ color: 0xbeebe4, alpha: 0.85, width: 1.4 });
  body
    .addChild(new Graphics())
    .poly([-14, 0, -10, -5, 7, -6, 15, 0, 7, 6, -10, 5])
    .fill(timber ? 0xa2613a : 0xba904c)
    .stroke({ color: 0x372929, width: 2 })
    .poly([-11, 0, -8, -3, 6, -4, 11, 0, 6, 4, -8, 3])
    .fill(timber ? 0xe1b579 : 0xd7bc76)
    .rect(-4, -4, 3, 8)
    .fill(0x885630);
  const paddler = body
    .addChild(new Graphics())
    .ellipse(-2, 0, 3, 4)
    .fill(0xb96742)
    .circle(1, -1, 2.2)
    .fill(0x4b332c)
    .moveTo(-3, -5)
    .lineTo(5, 8)
    .stroke({ color: 0x69432d, width: 1.5 })
    .poly([4, 7, 6, 6, 9, 10, 7, 12])
    .fill(0xeac78a);
  return { body, wake, paddler, timber };
}

export function ship(planet: boolean) {
  const { body, wake, paddler } = boat(true);
  const hold = new Graphics()
    .poly([-21, 0, -16, -7, 8, -7, 19, 0, 8, 7, -16, 7])
    .fill(0xa2613a)
    .stroke({ color: 0x372929, width: 2 });
  body.addChildAt(hold, 0);
  const cargo = body
    .addChild(new Graphics())
    .rect(-16, -4, 8, 8)
    .fill(0xf2c164)
    .stroke({ color: 0x573722, width: 1 })
    .moveTo(-12, -4)
    .lineTo(-12, 4)
    .stroke({ color: 0x573722, width: 1 });
  paddler.x = -5;
  const mate = body
    .addChild(new Graphics())
    .ellipse(6, 0, 3, 4)
    .fill(0x467575)
    .circle(7, -1, 2.2)
    .fill(0x4b332c);
  const sail = body
    .addChild(new Graphics())
    .poly([-2, -10, 4, -5, 4, 5, -2, 10, 0, 0])
    .fill(0xffe7b0)
    .stroke({ color: 0x71482e, width: 1 })
    .moveTo(-2, -11)
    .lineTo(-2, 11)
    .stroke({ color: 0x583b29, width: 1.5 });
  function update(p: Person | undefined, crew: ReturnType<typeof crewAtSea>, selected: number) {
    if (!p?.crossing || crew?.captainId !== p.id) {
      body.visible = false;
      return;
    }
    body.visible = true;
    hold.visible = !!p.crossing.supplyShore;
    cargo.visible = !!p.cargo;
    const { launch, returning, damaged, mateId } = p.crossing;
    const dx = p.at.x - launch.x;
    const sign = returning ? -1 : 1;
    body.rotation = Math.atan2(
      sign * (p.at.y - launch.y),
      sign * (planet ? longitude(dx, circumference / tile) : dx),
    );
    body.zIndex = p.id === selected || (crew.paired && mateId === selected) ? 1 : 0;
    wake.visible = p.goal.code === "Sailed" || p.goal.code === "BoardedShip";
    mate.visible = crew.paired;
    sail.visible = !damaged && p.goal.code !== "FurledSail";
  }
  return { body, wake, mate, sail, hold, cargo, update };
}
