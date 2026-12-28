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

const ink = 0x372929;

function seafarer(x: number, cloth: number, light: number) {
  return new Graphics()
    .ellipse(x, 0, 3.5, 4.3)
    .fill(ink)
    .ellipse(x - 0.5, 0, 2.6, 3.3)
    .fill(cloth)
    .poly([x - 2.5, -1, x - 1, -2.5, x + 1, 0, x - 1, 1.5])
    .fill(light)
    .circle(x + 2.2, -0.5, 2.5)
    .fill(ink)
    .circle(x + 2.8, -0.3, 1.7)
    .fill(0xc88256)
    .ellipse(x + 1.4, -1, 1.6, 1.8)
    .fill(0x614037)
    .rect(x + 1, -2.3, 1.3, 0.8)
    .fill(0x98674a);
}

// The sharpened bow points along the course. The wake sits below every hull.
function vessel(timber: boolean) {
  const body = new Container();
  const wake = body
    .addChild(new Graphics())
    .moveTo(14, -1)
    .lineTo(9, -6)
    .lineTo(-2, -8)
    .lineTo(-12, -5)
    .lineTo(-22, -7)
    .moveTo(14, 1)
    .lineTo(9, 6)
    .lineTo(-2, 8)
    .lineTo(-12, 5)
    .lineTo(-22, 7)
    .stroke({ color: 0x66b6b5, alpha: 0.7, width: 2 })
    .moveTo(11, -5.5)
    .lineTo(6, -7)
    .lineTo(2, -7.5)
    .moveTo(10, 6)
    .lineTo(5, 7.5)
    .moveTo(-11, -4)
    .lineTo(-17, -5.5)
    .lineTo(-21, -5)
    .moveTo(-10, 4)
    .lineTo(-17, 5.5)
    .moveTo(-19, 6)
    .lineTo(-22, 6.5)
    .moveTo(-22, -5)
    .lineTo(-25, -4)
    .stroke({ color: 0xd4f3da, alpha: 0.85, width: 1.2 });
  const hull = body
    .addChild(new Graphics())
    .poly([-14, 0, -10, -5, 7, -6, 15, 0, 7, 6, -10, 5])
    .fill(timber ? 0xae7248 : 0xc49d59)
    .stroke({ color: ink, width: 2 })
    .poly([-12, 0.5, -8, 2.5, 7, 3.5, 13, 0, 7, 5, -9, 4])
    .fill(timber ? 0x75412f : 0x93713f)
    .poly([-11, 0, -8, -2.5, 6, -4, 11, 0, 6, 3.5, -8, 3])
    .fill(timber ? 0x65412f : 0x967340)
    .poly([-9, 0, -6, -1.5, 6, -2, 9, 0, 6, 2.5, -6, 2])
    .fill(timber ? 0xb68150 : 0xd0aa63)
    .moveTo(-10, -3.8)
    .lineTo(6.8, -4.9)
    .lineTo(12.4, -0.8)
    .stroke({ color: timber ? 0xe9b97b : 0xf2d89a, width: 1 })
    .moveTo(-7, 1)
    .lineTo(5, 0.8)
    .stroke({ color: 0x70442e, width: 0.8, alpha: 0.8 });
  if (timber) {
    hull.rect(-5.5, -3.6, 2.5, 7.3).fill(0x75462f).rect(-5.5, -3.6, 2, 1.2).fill(0xe1ae6c);
  } else {
    for (const x of [-7, 4]) {
      hull
        .moveTo(x, -3.7)
        .lineTo(x + 1, 3.7)
        .stroke({ color: 0x745033, width: 2 })
        .moveTo(x - 0.4, -3.7)
        .lineTo(x + 0.6, 3.5)
        .stroke({ color: 0xe7c582, width: 0.8 });
    }
  }
  const paddler = body
    .addChild(seafarer(-2, 0xa34f39, 0xd48759))
    .moveTo(-3, -5)
    .lineTo(5, 8)
    .stroke({ color: ink, width: 1.8 })
    .moveTo(-3, -5)
    .lineTo(5, 8)
    .stroke({ color: 0xc9935e, width: 0.8 })
    .poly([4, 7, 6, 6, 9, 10, 7, 12])
    .fill(0xbb7849)
    .stroke({ color: ink, width: 0.9 })
    .moveTo(5.5, 7.5)
    .lineTo(7.5, 10.5)
    .stroke({ color: 0xf3cc8e, width: 1 });
  return { body, wake, hull, paddler };
}

export function boat(timber: boolean) {
  const { body, wake, paddler } = vessel(timber);
  return { body, wake, paddler, timber };
}

export function ship(planet: boolean) {
  const { body, wake, hull, paddler } = vessel(true);
  const hold = new Graphics()
    .poly([-21, 0, -16, -7, 8, -7, 19, 0, 8, 7, -16, 7])
    .fill(0x9c5c3b)
    .stroke({ color: ink, width: 2 })
    .poly([-18, 0, -15, -4, 8, -4, 15, 0, 8, 4, -15, 4])
    .fill(0x5d3e31)
    .poly([-17, 0, -14, -2.5, 8, -2.5, 13, 0, 8, 3, -14, 3])
    .fill(0xc18c5c)
    .moveTo(-17, 1.5)
    .lineTo(8, 1.5)
    .lineTo(13, 0)
    .stroke({ color: 0x93613f, width: 0.9 })
    .moveTo(-19, -0.5)
    .lineTo(-15.5, -5.7)
    .lineTo(8, -5.7)
    .lineTo(17, -0.6)
    .stroke({ color: 0xecc08a, width: 1.1 })
    .moveTo(-15, 5.5)
    .lineTo(7.5, 5.5)
    .lineTo(14, 2.6)
    .stroke({ color: 0x6b3d30, width: 1.1 });
  body.addChildAt(hold, 1);
  const cargo = body
    .addChild(new Graphics())
    .rect(-16, -4, 8, 8)
    .fill(0xa16a42)
    .stroke({ color: ink, width: 1 })
    .rect(-15.3, -3.4, 6.7, 5.7)
    .fill(0xe3b776)
    .moveTo(-15.3, -0.5)
    .lineTo(-8.6, -0.5)
    .stroke({ color: 0xac784a, width: 0.8 })
    .moveTo(-13.3, -4)
    .lineTo(-13.3, 3.7)
    .moveTo(-10.4, -4)
    .lineTo(-10.4, 3.7)
    .stroke({ color: 0x6e4d35, width: 1.1 });
  paddler.x = -5;
  const mate = body.addChild(seafarer(6, 0x396d66, 0x83ada0));
  const sail = body
    .addChild(new Graphics())
    .poly([-2, -10, 4, -5, 4, 5, -2, 10, 0, 0])
    .fill(0xf3d69c)
    .stroke({ color: ink, width: 1 })
    .poly([-1, -8, 2.8, -5, 3, 3.5, 0, 6, 1.4, 0])
    .fill(0xffedbe)
    .poly([3.5, -4, 3.6, 4.6, -1, 8.7, 1.9, 3])
    .fill(0xc89966)
    .moveTo(1, -5.5)
    .lineTo(2.3, -1)
    .lineTo(2.1, 2)
    .stroke({ color: 0xe1bd88, width: 0.8 })
    .moveTo(-2, -11)
    .lineTo(-2, 11)
    .stroke({ color: 0x583b29, width: 1.5 })
    .moveTo(-2, -5)
    .lineTo(-2, 4)
    .stroke({ color: 0xc38f56, width: 0.8 });
  function update(p: Person | undefined, crew: ReturnType<typeof crewAtSea>, selected: number) {
    if (!p?.crossing || crew?.captainId !== p.id) {
      body.visible = false;
      return;
    }
    body.visible = true;
    hold.visible = !!p.crossing.supplyShore;
    hull.visible = !hold.visible;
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
