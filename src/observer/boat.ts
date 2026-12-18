import { Container, Graphics } from "pixi.js";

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
