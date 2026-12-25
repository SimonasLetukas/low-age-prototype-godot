using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests
{
    public partial class IShapeExtensionsTests
    {
        public static IEnumerable<object[]> GetExpectedPositionsByMapShape()
        {
            yield return new object[]
            {
                new Data.Map(), 
                new Vector2Int(0, 0),
                new Vector2Int(1, 1),
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0)
                }
            };
            
            yield return new object[]
            {
                new Data.Map(), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 2),
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0),
                    new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), new Vector2Int(3, 1)
                }
            };
        }

        [Theory]
        [MemberData(nameof(GetExpectedPositionsByMapShape))]
        public void ToPositions_ShouldReturnExpectedPositions_WhenShapeIsMap(Data.Map map,
            Vector2Int centerPoint, Vector2Int mapSize, Vector2Int[] expectedPositions)
        {
            map.ToPositions(centerPoint, mapSize).Should().BeEquivalentTo(expectedPositions);
        }
        
        /*
        m centerPoint-included
        q centerPoint-excluded
        w size-included
        o size-excluded
        x included
        . excluded
         */
        public static IEnumerable<object[]> GetExpectedPositionsByLineShape()
        {
            /*
            mxx
             */
            yield return new object[]
            {
                new Line(2), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                }
            };
            
            /*
            m
            x
            x
             */
            yield return new object[]
            {
                new Line(2), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), 
                    new Vector2Int(0, 1), 
                    new Vector2Int(0, 2), 
                }
            };
            
            /*
            xxm
             */
            yield return new object[]
            {
                new Line(2), 
                new Vector2Int(2, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                }
            };
            
            /*
            x
            x
            m
             */
            yield return new object[]
            {
                new Line(2), 
                new Vector2Int(0, 2),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), 
                    new Vector2Int(0, 1), 
                    new Vector2Int(0, 2), 
                }
            };
            
            /*
            qxx
             */
            yield return new object[]
            {
                new Line(2, 0), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(1, 0), new Vector2Int(2, 0), 
                }
            };
            
            /*
            q
            x
            x
             */
            yield return new object[]
            {
                new Line(2, 0), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 1), 
                    new Vector2Int(0, 2), 
                }
            };
            
            /*
            xxq
             */
            yield return new object[]
            {
                new Line(2, 0), 
                new Vector2Int(2, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0),
                }
            };
            
            /*
            x
            x
            q
             */
            yield return new object[]
            {
                new Line(2, 0), 
                new Vector2Int(0, 2),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), 
                    new Vector2Int(0, 1), 
                }
            };
            
            /*
            q.x
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(2, 0), 
                }
            };
            
            /*
            q
            .
            x
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 2), 
                }
            };
            
            /*
            x.q
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(2, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0),
                }
            };
            
            /*
            x
            .
            q
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(0, 2),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), 
                }
            };
            
            /*
            mwx
             */
            yield return new object[]
            {
                new Line(1), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                }
            };
            
            /*
            m
            w
            x
             */
            yield return new object[]
            {
                new Line(1), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), 
                    new Vector2Int(0, 1), 
                    new Vector2Int(0, 2), 
                }
            };
            
            /*
            xmw
             */
            yield return new object[]
            {
                new Line(1), 
                new Vector2Int(1, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                }
            };
            
            /*
            x
            m
            w
             */
            yield return new object[]
            {
                new Line(1), 
                new Vector2Int(0, 1),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), 
                    new Vector2Int(0, 1), 
                    new Vector2Int(0, 2), 
                }
            };
            
            /*
            qox
             */
            yield return new object[]
            {
                new Line(1, 0), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(2, 0), 
                }
            };
            
            /*
            q
            o
            x
             */
            yield return new object[]
            {
                new Line(1, 0), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 2), 
                }
            };
            
            /*
            xqo
             */
            yield return new object[]
            {
                new Line(1, 0), 
                new Vector2Int(1, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0),
                }
            };
            
            /*
            x
            q
            o
             */
            yield return new object[]
            {
                new Line(1, 0), 
                new Vector2Int(0, 1),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), 
                }
            };
            
            /*
            qo.x
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(3, 0), 
                }
            };
            
            /*
            q
            o
            .
            x
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 3), 
                }
            };
            
            /*
            x.qo
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(2, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0),
                }
            };
            
            /*
            x
            .
            q
            o
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(0, 2),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), 
                }
            };
            
            /*
            mxx
            wxx
             */
            yield return new object[]
            {
                new Line(2), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), 
                }
            };
            
            /*
            mw
            xx
            xx
             */
            yield return new object[]
            {
                new Line(2), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), 
                    new Vector2Int(0, 2), new Vector2Int(1, 2), 
                }
            };
            
            /*
            xxm
            xxw
             */
            yield return new object[]
            {
                new Line(2), 
                new Vector2Int(2, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), 
                }
            };
            
            /*
            xx
            xx
            mw
             */
            yield return new object[]
            {
                new Line(2), 
                new Vector2Int(0, 2),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), 
                    new Vector2Int(0, 2), new Vector2Int(1, 2), 
                }
            };
            
            /*
            qxx
            oxx
             */
            yield return new object[]
            {
                new Line(2, 0), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(1, 0), new Vector2Int(2, 0), 
                    new Vector2Int(1, 1), new Vector2Int(2, 1), 
                }
            };
            
            /*
            qo
            xx
            xx
             */
            yield return new object[]
            {
                new Line(2, 0), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 1), new Vector2Int(1, 1), 
                    new Vector2Int(0, 2), new Vector2Int(1, 2), 
                }
            };
            
            /*
            xxq
            xxo
             */
            yield return new object[]
            {
                new Line(2, 0), 
                new Vector2Int(2, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0),
                    new Vector2Int(0, 1), new Vector2Int(1, 1),
                }
            };
            
            /*
            xx
            xx
            qo
             */
            yield return new object[]
            {
                new Line(2, 0), 
                new Vector2Int(0, 2),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), 
                }
            };
            
            /*
            q.x
            o.x
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(2, 0), 
                    new Vector2Int(2, 1), 
                }
            };
            
            /*
            qo
            ..
            xx
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 2), new Vector2Int(1, 2), 
                }
            };
            
            /*
            x.q
            x.o
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(2, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 2),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0),
                    new Vector2Int(0, 1),
                }
            };
            
            /*
            xx
            ..
            qo
             */
            yield return new object[]
            {
                new Line(2, 1), 
                new Vector2Int(0, 2),
                new Vector2Int(4, 5),
                new Vector2Int(2, 1),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0),
                }
            };
            
            /*
            mwx
            wwx
            wwx
             */
            yield return new object[]
            {
                new Line(1), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 3),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), 
                    new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(2, 2), 
                }
            };
            
            /*
            mww
            www
            xxx
             */
            yield return new object[]
            {
                new Line(1), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(3, 2),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), 
                    new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(2, 2), 
                }
            };
            
            /*
            xmw
            xww
            xww
             */
            yield return new object[]
            {
                new Line(1), 
                new Vector2Int(1, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 3),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), 
                    new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(2, 2), 
                }
            };
            
            /*
            xxx
            mww
            www
             */
            yield return new object[]
            {
                new Line(1), 
                new Vector2Int(0, 1),
                new Vector2Int(4, 5),
                new Vector2Int(3, 2),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), 
                    new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(2, 2), 
                }
            };
            
            /*
            qox
            oox
            oox
             */
            yield return new object[]
            {
                new Line(1, 0), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 3),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(2, 0), 
                    new Vector2Int(2, 1), 
                    new Vector2Int(2, 2), 
                }
            };
            
            /*
            qoo
            ooo
            xxx
             */
            yield return new object[]
            {
                new Line(1, 0), 
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(3, 2),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(2, 2), 
                }
            };
            
            /*
            xqo
            xoo
            xoo
             */
            yield return new object[]
            {
                new Line(1, 0), 
                new Vector2Int(1, 0),
                new Vector2Int(4, 5),
                new Vector2Int(2, 3),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0),
                    new Vector2Int(0, 1), 
                    new Vector2Int(0, 2), 
                }
            };
            
            /*
            xxx
            qoo
            ooo
             */
            yield return new object[]
            {
                new Line(1, 0), 
                new Vector2Int(0, 1),
                new Vector2Int(4, 5),
                new Vector2Int(3, 2),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                }
            };
            
            /*
            qo.xx
            oo.xx
            oo.xx
             */
            yield return new object[]
            {
                new Line(3, 1), 
                new Vector2Int(0, 0),
                new Vector2Int(5, 5),
                new Vector2Int(2, 3),
                IsometricRotation.BottomRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(3, 0), new Vector2Int(4, 0), 
                    new Vector2Int(3, 1), new Vector2Int(4, 1), 
                    new Vector2Int(3, 2), new Vector2Int(4, 2), 
                }
            };
            
            /*
            qoo
            ooo
            ...
            xxx
            xxx
             */
            yield return new object[]
            {
                new Line(3, 1), 
                new Vector2Int(0, 0),
                new Vector2Int(5, 5),
                new Vector2Int(3, 2),
                IsometricRotation.BottomLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 3), new Vector2Int(1, 3), new Vector2Int(2, 3), 
                    new Vector2Int(0, 4), new Vector2Int(1, 4), new Vector2Int(2, 4), 
                }
            };
            
            /*
            xx.qo
            xx.oo
            xx.oo
             */
            yield return new object[]
            {
                new Line(3, 1), 
                new Vector2Int(3, 0),
                new Vector2Int(5, 5),
                new Vector2Int(2, 3),
                IsometricRotation.TopLeft,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), 
                    new Vector2Int(0, 2), new Vector2Int(1, 2), 
                }
            };
            
            /*
            xxx
            xxx
            ...
            qoo
            ooo
             */
            yield return new object[]
            {
                new Line(3, 1), 
                new Vector2Int(0, 3),
                new Vector2Int(5, 5),
                new Vector2Int(3, 2),
                IsometricRotation.TopRight,
                
                // Expected:
                new []
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), 
                }
            };
        }

        [Theory]
        [MemberData(nameof(GetExpectedPositionsByLineShape))]
        public void ToPositions_ShouldReturnExpectedPositions_WhenShapeIsLine(Line line, Vector2Int centerPoint, 
            Vector2Int mapSize, Vector2Int actorSize, IsometricRotation actorRotation, 
            Vector2Int[] expectedPositions)
        {
            line.ToPositions(centerPoint, mapSize, actorSize, actorRotation).Should().BeEquivalentTo(expectedPositions);
        }

        /*
        m centerPoint-included
        q centerPoint-excluded
        w size-included
        o size-excluded
        x included
        . excluded
         */
        public static IEnumerable<object[]> GetExpectedPositionsByCircleShape()
        {
            /*
            m
             */
            yield return new object[]
            {
                new Circle(0, -1),
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),

                // Expected:
                new[]
                {
                    new Vector2Int(0, 0)
                }
            };
            
            /*
            
             */
            yield return new object[]
            {
                new Circle(0, 0),
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),

                // Expected:
                new Vector2Int[]{}
            };

            #region BubblyCircle

            /*
            q.x
            ..x
            xx
             */
            yield return new object[]
            {
                new Circle(2, 1),
                new Vector2Int(0, 0),
                new Vector2Int(4, 5),
                new Vector2Int(1, 1),

                // Expected:
                new[]
                {
                    new Vector2Int(2, 0), 
                    new Vector2Int(2, 1), 
                    new Vector2Int(0, 2), new Vector2Int(1, 2),
                }
            };
            
            /*
              xx
             x..
            x...
            x..q
            x...
             */
            yield return new object[]
            {
                new Circle(3, 2),
                new Vector2Int(4, 4),
                new Vector2Int(5, 6),
                new Vector2Int(1, 1),

                // Expected:
                new[]
                {
                    new Vector2Int(3, 1), new Vector2Int(4, 1), 
                    new Vector2Int(2, 2),
                    new Vector2Int(1, 3),
                    new Vector2Int(1, 4),
                    new Vector2Int(1, 5),
                }
            };
            
            /*
            xxxx
            xxxxx
            ...xxx
            ....xxx
            .....xx
            qo...xx
            oo...xx
            oo...xx
             */
            yield return new object[]
            {
                new Circle(5, 3),
                new Vector2Int(0, 5),
                new Vector2Int(7, 8),
                new Vector2Int(2, 3),

                // Expected:
                new[]
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0), 
                    new Vector2Int(0, 1), new Vector2Int(1, 1),  new Vector2Int(2, 1),  new Vector2Int(3, 1),  new Vector2Int(4, 1), 
                    new Vector2Int(3, 2), new Vector2Int(4, 2), new Vector2Int(5, 2), 
                    new Vector2Int(4, 3), new Vector2Int(5, 3), new Vector2Int(6, 3), 
                    new Vector2Int(5, 4), new Vector2Int(6, 4), 
                    new Vector2Int(5, 5), new Vector2Int(6, 5), 
                    new Vector2Int(5, 6), new Vector2Int(6, 6), 
                    new Vector2Int(5, 7), new Vector2Int(6, 7), 
                }
            };

            #endregion SharpCircle
            
            #region SharpCircle

            /*
            /*
            q.x
            .x
            x
             #1#
            yield return new object[]
            {
                new Circle(2, 1),
                new Vector2<int>(0, 0),
                new Vector2<int>(4, 5),
                new Vector2<int>(1, 1),

                // Expected:
                new[]
                {
                    new Vector2<int>(2, 0), 
                    new Vector2<int>(1, 1), 
                    new Vector2<int>(0, 2),
                }
            };
            
            /*
               x
             xx.
             x..
            x..q
             x..
             #1#
            yield return new object[]
            {
                new Circle(3, 2),
                new Vector2<int>(4, 4),
                new Vector2<int>(5, 6),
                new Vector2<int>(1, 1),

                // Expected:
                new[]
                {
                    new Vector2<int>(4, 1), 
                    new Vector2<int>(2, 2), new Vector2<int>(3, 2), 
                    new Vector2<int>(2, 3),
                    new Vector2<int>(1, 4),
                    new Vector2<int>(2, 5),
                }
            };
            
            /*
            xx
            xxxxx
            ..xxxx
            ....xx
            ....xx
            qo...xx
            oo...xx
            oo...xx
             #1#
            yield return new object[]
            {
                new Circle(5, 3),
                new Vector2<int>(0, 5),
                new Vector2<int>(7, 8),
                new Vector2<int>(2, 3),

                // Expected:
                new[]
                {
                    new Vector2<int>(0, 0), new Vector2<int>(1, 0), 
                    new Vector2<int>(0, 1), new Vector2<int>(1, 1),  new Vector2<int>(2, 1),  new Vector2<int>(3, 1),  new Vector2<int>(4, 1), 
                    new Vector2<int>(2, 2),  new Vector2<int>(3, 2),  new Vector2<int>(4, 2), new Vector2<int>(5, 2), 
                    new Vector2<int>(4, 3), new Vector2<int>(5, 3), 
                    new Vector2<int>(4, 4), new Vector2<int>(5, 4), 
                    new Vector2<int>(5, 5), new Vector2<int>(6, 5), 
                    new Vector2<int>(5, 6), new Vector2<int>(6, 6), 
                    new Vector2<int>(5, 7), new Vector2<int>(6, 7), 
                }
            };
            */

            #endregion SharpCircle
        }
        
        [Theory]
        [MemberData(nameof(GetExpectedPositionsByCircleShape))]
        public void ToPositions_ShouldReturnExpectedPositions_WhenShapeIsCircle(Circle circle, 
            Vector2Int centerPoint, Vector2Int mapSize, Vector2Int actorSize, 
            Vector2Int[] expectedPositions)
        {
            circle.ToPositions(centerPoint, mapSize, actorSize).Should().BeEquivalentTo(expectedPositions);
        }

        /*
        Custom areas turning with their actor (written for its default rotation, as offsets from its first tile), around
        an actor whose first tile is at (10, 10): o its first tile, w the rest of it, x the area.
         */
        public static IEnumerable<object[]> GetExpectedPositionsByTurnedCustomShape()
        {
            /* a 1x1 actor, BottomRight
            oxx
            .x.
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(1, 0), new Vector2Int(2, 1)), new Area(new Vector2Int(1, 1), new Vector2Int(1, 1))]),
                IsometricRotation.BottomRight,
                new Vector2Int(1, 1),
                new[] { new Vector2Int(11, 10), new Vector2Int(11, 11), new Vector2Int(12, 10) }
            };

            /* a 1x1 actor, BottomLeft
            .o
            xx
            .x
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(1, 0), new Vector2Int(2, 1)), new Area(new Vector2Int(1, 1), new Vector2Int(1, 1))]),
                IsometricRotation.BottomLeft,
                new Vector2Int(1, 1),
                new[] { new Vector2Int(9, 11), new Vector2Int(10, 11), new Vector2Int(10, 12) }
            };

            /* a 1x1 actor, TopLeft
            .x.
            xxo
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(1, 0), new Vector2Int(2, 1)), new Area(new Vector2Int(1, 1), new Vector2Int(1, 1))]),
                IsometricRotation.TopLeft,
                new Vector2Int(1, 1),
                new[] { new Vector2Int(8, 10), new Vector2Int(9, 9), new Vector2Int(9, 10) }
            };

            /* a 1x1 actor, TopRight
            x.
            xx
            o.
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(1, 0), new Vector2Int(2, 1)), new Area(new Vector2Int(1, 1), new Vector2Int(1, 1))]),
                IsometricRotation.TopRight,
                new Vector2Int(1, 1),
                new[] { new Vector2Int(10, 8), new Vector2Int(10, 9), new Vector2Int(11, 9) }
            };

            /* a 2x1 actor, BottomRight
            xx.
            xow
            xx.
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(-1, -1), new Vector2Int(2, 3))]),
                IsometricRotation.BottomRight,
                new Vector2Int(2, 1),
                new[] { new Vector2Int(9, 9), new Vector2Int(9, 10), new Vector2Int(9, 11), new Vector2Int(10, 9), new Vector2Int(10, 10), new Vector2Int(10, 11) }
            };

            /* a 2x1 actor, BottomLeft
            xxx
            xox
            .w.
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(-1, -1), new Vector2Int(2, 3))]),
                IsometricRotation.BottomLeft,
                new Vector2Int(1, 2),
                new[] { new Vector2Int(9, 9), new Vector2Int(9, 10), new Vector2Int(10, 9), new Vector2Int(10, 10), new Vector2Int(11, 9), new Vector2Int(11, 10) }
            };

            /* a 2x1 actor, TopLeft
            .xx
            owx
            .xx
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(-1, -1), new Vector2Int(2, 3))]),
                IsometricRotation.TopLeft,
                new Vector2Int(2, 1),
                new[] { new Vector2Int(11, 9), new Vector2Int(11, 10), new Vector2Int(11, 11), new Vector2Int(12, 9), new Vector2Int(12, 10), new Vector2Int(12, 11) }
            };

            /* a 2x1 actor, TopRight
            .o.
            xwx
            xxx
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(-1, -1), new Vector2Int(2, 3))]),
                IsometricRotation.TopRight,
                new Vector2Int(1, 2),
                new[] { new Vector2Int(9, 11), new Vector2Int(9, 12), new Vector2Int(10, 11), new Vector2Int(10, 12), new Vector2Int(11, 11), new Vector2Int(11, 12) }
            };

            /* a 3x2 actor, BottomRight
            owwx
            wwwx
            x...
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(3, 0), new Vector2Int(1, 2)), new Area(new Vector2Int(0, 2), new Vector2Int(1, 1))]),
                IsometricRotation.BottomRight,
                new Vector2Int(3, 2),
                new[] { new Vector2Int(10, 12), new Vector2Int(13, 10), new Vector2Int(13, 11) }
            };

            /* a 3x2 actor, BottomLeft
            xow
            .ww
            .ww
            .xx
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(3, 0), new Vector2Int(1, 2)), new Area(new Vector2Int(0, 2), new Vector2Int(1, 1))]),
                IsometricRotation.BottomLeft,
                new Vector2Int(2, 3),
                new[] { new Vector2Int(9, 10), new Vector2Int(10, 13), new Vector2Int(11, 13) }
            };

            /* a 3x2 actor, TopLeft
            ...x
            xoww
            xwww
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(3, 0), new Vector2Int(1, 2)), new Area(new Vector2Int(0, 2), new Vector2Int(1, 1))]),
                IsometricRotation.TopLeft,
                new Vector2Int(3, 2),
                new[] { new Vector2Int(9, 10), new Vector2Int(9, 11), new Vector2Int(12, 9) }
            };

            /* a 3x2 actor, TopRight
            xx.
            ow.
            ww.
            wwx
             */
            yield return new object[]
            {
                new Custom([new Area(new Vector2Int(3, 0), new Vector2Int(1, 2)), new Area(new Vector2Int(0, 2), new Vector2Int(1, 1))]),
                IsometricRotation.TopRight,
                new Vector2Int(2, 3),
                new[] { new Vector2Int(10, 9), new Vector2Int(11, 9), new Vector2Int(12, 12) }
            };

        }

        [Theory]
        [MemberData(nameof(GetExpectedPositionsByTurnedCustomShape))]
        public void ToPositions_ShouldTurnCustomAreasWithTheActor_AboutItsFootprint(Custom custom,
            IsometricRotation rotation, Vector2Int actorSize, Vector2Int[] expectedPositions)
        {
            custom.ToPositions(new Vector2Int(10, 10), new Vector2Int(30, 30), actorSize, rotation)
                .Should().BeEquivalentTo(expectedPositions);
        }

        //   0123456
        // 0 _ooo___    a 3x3 entity at (1, 1): each side's line, as wide as it, aimed at any tile beyond the side
        // 1 oxxxo__
        // 2 oxxxo__
        // 3 oxxxo__
        // 4 _ooo___
        [Theory]
        [InlineData(4, 1, 4, 1, 4, 3)]
        [InlineData(4, 3, 4, 1, 4, 3)]
        [InlineData(6, 2, 4, 1, 4, 3)]
        [InlineData(0, 2, 0, 1, 0, 3)]
        [InlineData(2, 0, 1, 0, 3, 0)]
        [InlineData(1, 4, 1, 4, 3, 4)]
        [InlineData(6, 0, 4, 1, 4, 3)]
        public void ToPositionsTowards_ShouldLayTheLineAlongTheSideThePointIsBeyond(int pointX, int pointY,
            int fromX, int fromY, int toX, int toY)
        {
            var positions = new Line(length: 1, ignoreLength: 0).ToPositionsTowards(new Vector2Int(1, 1),
                new Vector2Int(3, 3), new Vector2Int(pointX, pointY), new Vector2Int(10, 10));

            positions.Should().BeEquivalentTo(IterateVector2Int.Positions(new Vector2Int(fromX, fromY),
                new Vector2Int(toX + 1, toY + 1)));
        }

        [Fact]
        public void ToPositionsTowards_ShouldTakeTheSideFarthestBeyond_AndTheOneAlongX_WhenEquallyFar()
        {
            ShapeExtensions.SideTowards(new Vector2Int(1, 1), new Vector2Int(2, 2), new Vector2Int(5, 0))
                .Should().Be(IsometricRotation.BottomRight);
            ShapeExtensions.SideTowards(new Vector2Int(1, 1), new Vector2Int(2, 2), new Vector2Int(3, 5))
                .Should().Be(IsometricRotation.BottomLeft);
            ShapeExtensions.SideTowards(new Vector2Int(1, 1), new Vector2Int(2, 2), new Vector2Int(0, 0))
                .Should().Be(IsometricRotation.TopLeft);
            ShapeExtensions.SideTowards(new Vector2Int(1, 1), new Vector2Int(2, 2), new Vector2Int(2, 2))
                .Should().BeNull();
        }

        [Fact]
        public void ToPositionsTowards_ShouldIncludeTheEntitysOwnTiles_UnlessIgnored()
        {
            new Line(length: 1).ToPositionsTowards(new Vector2Int(1, 1), new Vector2Int(2, 2), new Vector2Int(3, 1),
                new Vector2Int(10, 10)).Should().Contain(new Vector2Int(1, 1));
        }

        //   01234
        // 0 _ooo_    a 3x3 at (1, 1): the tiles next to each of its sides, no corners
        // 1 oxxxo
        // 2 oxxxo
        // 3 oxxxo
        // 4 _ooo_
        [Fact]
        public void SideLines_ShouldCoverTheTilesAlongEachSide_AsWideAsTheEntity_WithoutTheCorners()
        {
            var positions = new SideLines(length: 1, ignoreLength: 0).ToPositions(new Vector2Int(1, 1),
                new Vector2Int(10, 10), new Vector2Int(3, 3));

            positions.Should().BeEquivalentTo(new[]
            {
                new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0),
                new Vector2Int(4, 1), new Vector2Int(4, 2), new Vector2Int(4, 3),
                new Vector2Int(1, 4), new Vector2Int(2, 4), new Vector2Int(3, 4),
                new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(0, 3)
            });
        }

        [Fact]
        public void SideLines_ShouldFollowTheEntitysSize()
        {
            new SideLines(length: 1, ignoreLength: 0).ToPositions(new Vector2Int(1, 1), new Vector2Int(10, 10),
                new Vector2Int(2, 2)).Should().HaveCount(8, "two tiles along each of a 2x2's sides");
            new SideLines(length: 2, ignoreLength: 0).ToPositions(new Vector2Int(3, 3), new Vector2Int(10, 10))
                .Should().HaveCount(8, "two tiles out of each side of a 1x1");
        }

        [Fact]
        public void SideLines_ShouldIncludeTheEntitysOwnTiles_UnlessIgnored_AndBeCutAtTheMapsEdge()
        {
            new SideLines(length: 1).ToPositions(new Vector2Int(1, 1), new Vector2Int(10, 10), new Vector2Int(2, 2))
                .Should().Contain(new Vector2Int(1, 1)).And.HaveCount(12);
            new SideLines(length: 1, ignoreLength: 0).ToPositions(new Vector2Int(0, 0), new Vector2Int(10, 10),
                new Vector2Int(3, 3)).Should().HaveCount(6, "the sides beyond the map's edges are cut");
        }
    }
}
